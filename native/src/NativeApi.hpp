#pragma once

#include <cstdint>

namespace UE4SSDotNet
{
    constexpr int32_t AbiVersion = 1;

    struct ObjectHandle
    {
        int32_t index;
        int32_t serial_number;
    };

    struct PropertyData
    {
        void* property;
        uint64_t flags;
        int32_t offset;
        int32_t element_size;
        int32_t array_dimension;
        int32_t bool_byte_offset;
        int32_t bool_field_mask;
        int32_t bool_byte_mask;
    };

    struct HookFrame
    {
        void* object;
        void* function;
        void* stack;
        void* result;
    };

    enum class StringKind : int32_t
    {
        ObjectName = 0,
        ObjectPath = 1,
        ObjectFullName = 2,
        PropertyName = 3,
        PropertyTypeName = 4,
        StringValue = 5,
        NameValue = 6,
        TextValue = 7,
    };

    using ObjectVisitor = void (*)(void* object, void* state);
    using PropertyVisitor = void (*)(void* property, void* state);

    struct NativeApi
    {
        int32_t abi_version;
        int32_t size;
        void (*log)(int32_t level, const wchar_t* message);
        void* (*find_object)(const wchar_t* path);
        void* (*find_first_of)(const wchar_t* class_name);
        void (*find_all_of)(const wchar_t* class_name, ObjectVisitor visitor, void* state);
        ObjectHandle (*get_handle)(void* object);
        void* (*resolve_handle)(ObjectHandle handle);
        int32_t (*get_string)(StringKind kind, void* source, wchar_t* buffer, int32_t capacity);
        int32_t (*set_string)(StringKind kind, void* destination, const wchar_t* value);
        void* (*get_class)(void* object);
        int32_t (*is_a)(void* object, void* object_class);
        void* (*find_function)(void* object, const wchar_t* name);
        int32_t (*find_property)(void* structure, const wchar_t* name, PropertyData* data);
        void (*visit_properties)(void* structure, PropertyVisitor visitor, void* state);
        int32_t (*get_property)(void* property, PropertyData* data);
        int32_t (*get_parameters_size)(void* function);
        void (*initialize_parameters)(void* function, void* parameters);
        void (*destroy_parameters)(void* function, void* parameters);
        int32_t (*process_event)(void* object, void* function, void* parameters);
        void* (*get_hook_argument)(void* stack, void* property);
        int32_t (*register_hook)(void* function, int64_t token);
        void (*unregister_hook)(int64_t token);
    };

    struct ManagedApi
    {
        void (*tick)(float delta_seconds);
        void (*hook)(int64_t token, int32_t phase, const HookFrame* frame);
        void (*shutdown)();
    };

    const NativeApi& get_native_api();

    void set_hook_callback(void (*callback)(int64_t token, int32_t phase, const HookFrame* frame));

    void unregister_all_hooks();
}
