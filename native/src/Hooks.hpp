#pragma once

#include <cstdint>

#include "NativeApi.hpp"

namespace UE4SSDotNet
{
    void* get_hook_argument(void* stack, void* property);

    int32_t register_hook(void* function, int64_t token);

    void unregister_hook(int64_t token);

    int32_t skip_original(void* stack);

    void set_hook_callback(void (*callback)(int64_t token, int32_t phase, const HookFrame* frame));

    void unregister_all_hooks();
}
