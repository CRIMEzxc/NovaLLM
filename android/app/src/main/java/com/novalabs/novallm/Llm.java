package com.novalabs.novallm;

/** The on-phone AI (llama.cpp, see cpp/novallm.cpp). One model is loaded at a time. */
final class Llm {
    static boolean ready;

    static {
        try {
            System.loadLibrary("novallm");
            ready = true;
        } catch (UnsatisfiedLinkError e) {
            ready = false; // e.g. a phone with a processor the app wasn't built for
        }
    }

    interface Callback {
        /** A new piece of the answer (UTF-8). Return false to stop. */
        boolean token(byte[] piece);
    }

    /** Loads the model file. Null if it worked, otherwise the error text. */
    static native String load(String path);

    /** Writes an answer to the chat so far. Null if it worked, otherwise the error text. */
    static native String generate(String[] roles, String[] texts, float temperature, int contextSize, Callback callback);

    private Llm() { }
}
