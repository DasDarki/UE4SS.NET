#pragma once

#include <cstdint>

namespace UE4SSDotNet
{
    int32_t array_resize(void* property, void* address, int32_t count);

    int32_t array_insert(void* property, void* address, int32_t index, int32_t count);

    int32_t array_remove(void* property, void* address, int32_t index, int32_t count);

    int32_t container_count(void* property, void* address);

    int32_t container_capacity(void* property, void* address);

    void* container_element(void* property, void* address, int32_t index);

    void* container_value(void* property, void* address, int32_t index);

    int32_t container_find(void* property, void* address, const void* key);

    int32_t container_add(void* property, void* address, const void* key, const void* value);

    int32_t container_remove(void* property, void* address, int32_t index);

    int32_t container_clear(void* property, void* address);
}
