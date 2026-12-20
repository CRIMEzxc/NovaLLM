// The on-phone AI: loads a GGUF model with llama.cpp and streams the answer back to Java piece by piece.
#include <jni.h>
#include <android/log.h>
#include <algorithm>
#include <mutex>
#include <string>
#include <thread>
#include <vector>
#include "llama.h"

namespace {
std::mutex g_lock;
llama_model *g_model = nullptr;
std::string g_path;

std::string str(JNIEnv *env, jstring s) {
    const char *c = env->GetStringUTFChars(s, nullptr);
    std::string r(c);
    env->ReleaseStringUTFChars(s, c);
    return r;
}

// How many bytes at the start of buf form whole UTF-8 characters (a token can end in the middle of one).
size_t whole_utf8(const std::string &buf) {
    size_t i = buf.size(), back = 0;
    while (i > 0 && back < 4) {
        unsigned char c = buf[i - 1];
        if ((c & 0xC0) != 0x80) {  // the first byte of a character
            size_t need = c < 0x80 ? 1 : (c >> 5) == 6 ? 2 : (c >> 4) == 14 ? 3 : (c >> 3) == 30 ? 4 : 1;
            return back + 1 >= need ? buf.size() : i - 1;
        }
        --i;
        ++back;
    }
    return buf.size();
}
}  // namespace

extern "C" JNIEXPORT jstring JNICALL
Java_com_novalabs_novallm_Llm_load(JNIEnv *env, jclass, jstring jpath) {
    std::lock_guard<std::mutex> guard(g_lock);
    std::string path = str(env, jpath);
    if (g_model && g_path == path) return nullptr;
    if (g_model) { llama_model_free(g_model); g_model = nullptr; g_path.clear(); }
    static bool started = false;
    if (!started) { llama_backend_init(); started = true; }
    llama_model_params mp = llama_model_default_params();
    mp.n_gpu_layers = 0;
    g_model = llama_model_load_from_file(path.c_str(), mp);
    if (!g_model) return env->NewStringUTF("This model file could not be loaded. Delete it and download it again.");
    g_path = path;
    return nullptr;
}

// roles/texts: the chat so far. cb.token(byte[]) gets every new piece of the answer; returning false stops.
extern "C" JNIEXPORT jstring JNICALL
Java_com_novalabs_novallm_Llm_generate(JNIEnv *env, jclass, jobjectArray jroles, jobjectArray jtexts, jfloat temp, jint n_ctx, jobject cb) {
    std::lock_guard<std::mutex> guard(g_lock);
    if (!g_model) return env->NewStringUTF("No model is loaded.");
    const llama_vocab *vocab = llama_model_get_vocab(g_model);

    jsize n = env->GetArrayLength(jroles);
    std::vector<std::string> roles, texts;
    for (jsize i = 0; i < n; i++) {
        roles.push_back(str(env, (jstring) env->GetObjectArrayElement(jroles, i)));
        texts.push_back(str(env, (jstring) env->GetObjectArrayElement(jtexts, i)));
    }
    std::vector<llama_chat_message> chat;
    for (jsize i = 0; i < n; i++) chat.push_back({roles[i].c_str(), texts[i].c_str()});

    // The model's own chat format (it is stored in the GGUF file); ChatML if it has none.
    const char *tmpl = llama_model_chat_template(g_model, nullptr);
    if (!tmpl) tmpl = "chatml";
    std::vector<char> buf(8192);
    int len = llama_chat_apply_template(tmpl, chat.data(), chat.size(), true, buf.data(), (int32_t) buf.size());
    if (len > (int) buf.size()) { buf.resize(len); len = llama_chat_apply_template(tmpl, chat.data(), chat.size(), true, buf.data(), (int32_t) buf.size()); }
    if (len < 0) return env->NewStringUTF("This model's chat format is not supported.");
    std::string prompt(buf.data(), len);

    int n_prompt = -llama_tokenize(vocab, prompt.c_str(), (int32_t) prompt.size(), nullptr, 0, true, true);
    if (n_prompt <= 0) return env->NewStringUTF("Could not read the message.");
    if (n_prompt > n_ctx - 128) return env->NewStringUTF("This chat is too long for the model on the phone. Start a new chat.");
    std::vector<llama_token> tokens(n_prompt);
    llama_tokenize(vocab, prompt.c_str(), (int32_t) prompt.size(), tokens.data(), n_prompt, true, true);

    llama_context_params cp = llama_context_default_params();
    int threads = std::max(2, std::min(8, (int) std::thread::hardware_concurrency() - 2));
    cp.n_ctx = n_ctx;
    cp.n_batch = 512;
    cp.n_threads = threads;
    cp.n_threads_batch = threads;
    llama_context *ctx = llama_init_from_model(g_model, cp);
    if (!ctx) return env->NewStringUTF("Not enough memory for this model.");

    llama_sampler *smpl = llama_sampler_chain_init(llama_sampler_chain_default_params());
    llama_sampler_chain_add(smpl, llama_sampler_init_top_p(0.95f, 1));
    llama_sampler_chain_add(smpl, llama_sampler_init_temp(temp));
    llama_sampler_chain_add(smpl, llama_sampler_init_dist(LLAMA_DEFAULT_SEED));

    jclass cls = env->GetObjectClass(cb);
    jmethodID onToken = env->GetMethodID(cls, "token", "([B)Z");
    const char *error = nullptr;

    // the question, in pieces of at most one batch
    for (int at = 0; at < n_prompt && !error; at += cp.n_batch) {
        llama_batch b = llama_batch_get_one(tokens.data() + at, std::min((int) cp.n_batch, n_prompt - at));
        if (llama_decode(ctx, b) != 0) error = "The model could not read the message.";
    }

    std::string pending;
    int used = n_prompt;
    while (!error && used < n_ctx) {
        llama_token tok = llama_sampler_sample(smpl, ctx, -1);
        if (llama_vocab_is_eog(vocab, tok)) break;
        char piece[256];
        int k = llama_token_to_piece(vocab, tok, piece, sizeof(piece), 0, true);
        if (k > 0) pending.append(piece, k);
        size_t ok = whole_utf8(pending);
        if (ok > 0) {
            jbyteArray arr = env->NewByteArray((jsize) ok);
            env->SetByteArrayRegion(arr, 0, (jsize) ok, (const jbyte *) pending.data());
            jboolean go = env->CallBooleanMethod(cb, onToken, arr);
            env->DeleteLocalRef(arr);
            pending.erase(0, ok);
            if (!go) break;
        }
        llama_batch b = llama_batch_get_one(&tok, 1);
        if (llama_decode(ctx, b) != 0) error = "The model stopped unexpectedly.";
        used++;
    }

    llama_sampler_free(smpl);
    llama_free(ctx);
    return error ? env->NewStringUTF(error) : nullptr;
}
