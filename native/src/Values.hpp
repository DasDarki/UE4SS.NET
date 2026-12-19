#pragma once

#include <cstdint>

namespace UE4SSDotNet
{
    int32_t initialize_value(void* property, void* address);

    void destroy_value(void* property, void* address);

    int32_t copy_value(void* property, void* destination, const void* source);

    int32_t initialize_structure(void* structure, void* address);

    void destroy_structure(void* structure, void* address);

    int32_t copy_structure(void* structure, void* destination, const void* source);

    int32_t export_text(void* property, void* address, wchar_t* buffer, int32_t capacity);

    int32_t import_text(void* property, void* address, const wchar_t* text);
}
