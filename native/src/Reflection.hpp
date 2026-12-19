#pragma once

#include "NativeApi.hpp"

namespace UE4SSDotNet
{
    void* get_outer(void* object);

    void* get_super(void* structure);

    void* get_default_object(void* object_class);

    void* construct_object(void* object_class, void* outer);

    int32_t get_type(void* object, TypeData* data);

    void visit_types(ObjectVisitor visitor, void* state);

    void visit_functions(void* structure, ObjectVisitor visitor, void* state);

    void visit_enumeration(void* enumeration, EnumerationVisitor visitor, void* state);

    void* get_property_link(void* property, PropertyLink link);
}
