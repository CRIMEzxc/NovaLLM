#!/bin/bash
# Downloads llama.cpp (the engine of the on-phone AI) next to the app, at a fixed version.
set -e
TAG=${LLAMA_TAG:-b6000}
cd "$(dirname "$0")"
[ -d llama.cpp ] && exit 0
git clone --depth 1 --branch "$TAG" https://github.com/ggml-org/llama.cpp llama.cpp
