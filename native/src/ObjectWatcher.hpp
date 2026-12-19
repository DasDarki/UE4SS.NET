#pragma once

#include <cstdint>

namespace UE4SSDotNet
{
    int32_t watch_class(void* object_class, int64_t token);

    void unwatch_class(int64_t token);

    void report_created_objects(void (*callback)(int64_t token, void* object));

    void stop_watching();
}
