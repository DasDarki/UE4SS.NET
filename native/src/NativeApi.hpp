#pragma once

#include <cstdint>

namespace UE4SSDotNet
{
    constexpr int32_t AbiVersion = 4;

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

    struct TypeData
    {
        int32_t kind;
        int32_t size;
        int32_t alignment;
        uint32_t flags;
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
        ObjectClassName = 8,
    };

    enum class TypeKind : int32_t
    {
        None = 0,
        Class = 1,
        Structure = 2,
        Enumeration = 3,
        Function = 4,
    };

    enum class PropertyLink : int32_t
    {
        ArrayElement = 0,
        SetElement = 1,
        MapKey = 2,
        MapValue = 3,
        Structure = 4,
        Enumeration = 5,
        ObjectClass = 6,
        MetaClass = 7,
        Signature = 8,
        EnumerationValue = 9,
    };

    using ObjectVisitor = void (*)(void* object, void* state);
    using PropertyVisitor = void (*)(void* property, void* state);
    using EnumerationVisitor = void (*)(const wchar_t* name, int64_t value, void* state);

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
        void (*visit_properties)(void* structure, int32_t include_super, PropertyVisitor visitor, void* state);
        int32_t (*get_property)(void* property, PropertyData* data);
        int32_t (*get_parameters_size)(void* function);
        void (*initialize_parameters)(void* function, void* parameters);
        void (*destroy_parameters)(void* function, void* parameters);
        int32_t (*process_event)(void* object, void* function, void* parameters);
        void* (*get_hook_argument)(void* stack, void* property);
        int32_t (*register_hook)(void* function, int64_t token);
        void (*unregister_hook)(int64_t token);
        int32_t (*skip_original)(void* stack);
        void* (*get_outer)(void* object);
        void* (*get_super)(void* structure);
        void* (*get_default_object)(void* object_class);
        void* (*construct_object)(void* object_class, void* outer);
        int32_t (*get_type)(void* object, TypeData* data);
        void (*visit_types)(ObjectVisitor visitor, void* state);
        void (*visit_functions)(void* structure, ObjectVisitor visitor, void* state);
        void (*visit_enumeration)(void* enumeration, EnumerationVisitor visitor, void* state);
        void* (*get_property_link)(void* property, PropertyLink link);
        int32_t (*initialize_value)(void* property, void* address);
        void (*destroy_value)(void* property, void* address);
        int32_t (*copy_value)(void* property, void* destination, const void* source);
        int32_t (*initialize_structure)(void* structure, void* address);
        void (*destroy_structure)(void* structure, void* address);
        int32_t (*copy_structure)(void* structure, void* destination, const void* source);
        int32_t (*export_text)(void* property, void* address, wchar_t* buffer, int32_t capacity);
        int32_t (*import_text)(void* property, void* address, const wchar_t* text);
        int32_t (*array_resize)(void* property, void* address, int32_t count);
        int32_t (*array_insert)(void* property, void* address, int32_t index, int32_t count);
        int32_t (*array_remove)(void* property, void* address, int32_t index, int32_t count);
        int32_t (*container_count)(void* property, void* address);
        int32_t (*container_capacity)(void* property, void* address);
        void* (*container_element)(void* property, void* address, int32_t index);
        void* (*container_value)(void* property, void* address, int32_t index);
        int32_t (*container_find)(void* property, void* address, const void* key);
        int32_t (*container_add)(void* property, void* address, const void* key, const void* value);
        int32_t (*container_remove)(void* property, void* address, int32_t index);
        int32_t (*container_clear)(void* property, void* address);
        int32_t (*watch_class)(void* object_class, int64_t token);
        void (*unwatch_class)(int64_t token);
        void* (*create_receiver)(int64_t token);
        void (*release_receiver)(void* receiver);
        int32_t (*bind_delegate)(void* property, void* owner, void* address, void* receiver);
        int32_t (*unbind_delegate)(void* property, void* owner, void* address, void* receiver);
        void* (*reallocate_memory)(void* memory, int64_t size);
    };

    struct ManagedApi
    {
        void (*tick)(float delta_seconds);
        void (*hook)(int64_t token, int32_t phase, const HookFrame* frame);
        void (*shutdown)();
        void (*object_created)(int64_t token, void* object);
        void (*delegate_invoked)(int64_t token, void* parameters);
    };

    const NativeApi& get_native_api();
}
