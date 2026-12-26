#pragma once

#include <cstdint>

namespace UE4SSDotNet
{
    void* create_receiver(int64_t token);

    void release_receiver(void* receiver);

    int32_t bind_delegate(void* property, void* owner, void* address, void* receiver);

    int32_t unbind_delegate(void* property, void* owner, void* address, void* receiver);

    void set_delegate_callback(void (*callback)(int64_t token, void* parameters));

    void release_all_receivers();
}
