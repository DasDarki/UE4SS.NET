#include "Reflection.hpp"

#include <vector>

#include <Unreal/CoreUObject/UObject/Class.hpp>
#include <Unreal/CoreUObject/UObject/UnrealType.hpp>
#include <Unreal/NameTypes.hpp>
#include <Unreal/Property/FEnumProperty.hpp>
#include <Unreal/UObject.hpp>
#include <Unreal/UObjectGlobals.hpp>

#include "Guard.hpp"

using namespace RC;
using namespace RC::Unreal;

namespace UE4SSDotNet
{
    void* get_outer(void* object)
    {
        return static_cast<UObject*>(object)->GetOuterPrivate();
    }

    void* get_super(void* structure)
    {
        return static_cast<UStruct*>(structure)->GetSuperStruct();
    }

    void* get_default_object(void* object_class)
    {
        return static_cast<UClass*>(object_class)->GetClassDefaultObject().Get();
    }

    void* construct_object(void* object_class, void* outer)
    {
        return guarded<void*>(STR("Creating an object"), nullptr, [&]() -> void* {
            const FStaticConstructObjectParameters parameters{static_cast<UClass*>(object_class), static_cast<UObject*>(outer)};
            return UObjectGlobals::StaticConstructObject(parameters);
        });
    }

    int32_t get_type(void* object, TypeData* data)
    {
        return guarded<int32_t>(STR("Reading a type"), 0, [&]() -> int32_t {
            *data = {};
            auto* type = static_cast<UObject*>(object);
            if (type->IsA<UEnum>())
            {
                data->kind = static_cast<int32_t>(TypeKind::Enumeration);
                return 1;
            }
            if (!type->IsA<UStruct>())
            {
                return 0;
            }
            auto* structure = static_cast<UStruct*>(type);
            data->size = structure->GetPropertiesSize();
            data->alignment = structure->GetMinAlignment();
            if (type->IsA<UClass>())
            {
                data->kind = static_cast<int32_t>(TypeKind::Class);
                data->flags = static_cast<UClass*>(type)->GetClassFlags();
            }
            else if (type->IsA<UScriptStruct>())
            {
                data->kind = static_cast<int32_t>(TypeKind::Structure);
                data->flags = static_cast<uint32_t>(static_cast<UScriptStruct*>(type)->GetStructFlags());
            }
            else if (type->IsA<UFunction>())
            {
                data->kind = static_cast<int32_t>(TypeKind::Function);
                data->flags = static_cast<UFunction*>(type)->GetFunctionFlags();
            }
            return 1;
        });
    }

    void visit_types(ObjectVisitor visitor, void* state)
    {
        guarded_void(STR("Listing types"), [&] {
            std::vector<UObject*> types{};
            UObjectGlobals::ForEachUObject([&](UObject* object, int32, int32) {
                if (object && (object->IsA<UClass>() || object->IsA<UScriptStruct>() || object->IsA<UEnum>()))
                {
                    types.emplace_back(object);
                }
                return LoopAction::Continue;
            });
            for (auto* type : types)
            {
                visitor(type, state);
            }
        });
    }

    void visit_functions(void* structure, ObjectVisitor visitor, void* state)
    {
        guarded_void(STR("Listing functions"), [&] {
            for (auto* function : TFieldRange<UFunction>(static_cast<UStruct*>(structure), EFieldIterationFlags::None))
            {
                visitor(function, state);
            }
        });
    }

    void visit_enumeration(void* enumeration, EnumerationVisitor visitor, void* state)
    {
        guarded_void(STR("Listing enumeration values"), [&] {
            for (auto entry : static_cast<UEnum*>(enumeration)->ForEachName())
            {
                visitor(entry.Key.ToString().c_str(), entry.Value, state);
            }
        });
    }

    void* get_property_link(void* source, PropertyLink link)
    {
        return guarded<void*>(STR("Reading a property type"), nullptr, [&]() -> void* {
            auto* property = static_cast<FProperty*>(source);
            switch (link)
            {
            case PropertyLink::ArrayElement: {
                auto* array = CastField<FArrayProperty>(property);
                return array ? array->GetInner() : nullptr;
            }
            case PropertyLink::SetElement: {
                auto* set = CastField<FSetProperty>(property);
                return set ? set->GetElementProp() : nullptr;
            }
            case PropertyLink::MapKey: {
                auto* map = CastField<FMapProperty>(property);
                return map ? map->GetKeyProp() : nullptr;
            }
            case PropertyLink::MapValue: {
                auto* map = CastField<FMapProperty>(property);
                return map ? map->GetValueProp() : nullptr;
            }
            case PropertyLink::Structure: {
                auto* structure = CastField<FStructProperty>(property);
                return structure ? structure->GetStruct().Get() : nullptr;
            }
            case PropertyLink::Enumeration: {
                if (auto* enumeration = CastField<FEnumProperty>(property))
                {
                    return enumeration->GetEnum().Get();
                }
                auto* byte = CastField<FByteProperty>(property);
                return byte ? byte->GetEnum().Get() : nullptr;
            }
            case PropertyLink::EnumerationValue: {
                auto* enumeration = CastField<FEnumProperty>(property);
                return enumeration ? enumeration->GetUnderlyingProp() : nullptr;
            }
            case PropertyLink::ObjectClass: {
                if (auto* interface_property = CastField<FInterfaceProperty>(property))
                {
                    return interface_property->GetInterfaceClass().Get();
                }
                auto* object = CastField<FObjectPropertyBase>(property);
                return object ? object->GetPropertyClass().Get() : nullptr;
            }
            case PropertyLink::MetaClass: {
                if (auto* soft_class = CastField<FSoftClassProperty>(property))
                {
                    return soft_class->GetMetaClass().Get();
                }
                auto* object_class = CastField<FClassProperty>(property);
                return object_class ? object_class->GetMetaClass().Get() : nullptr;
            }
            case PropertyLink::Signature: {
                if (auto* single = CastField<FDelegateProperty>(property))
                {
                    return single->GetSignatureFunction().Get();
                }
                auto* multicast = CastField<FMulticastDelegateProperty>(property);
                return multicast ? multicast->GetSignatureFunction().Get() : nullptr;
            }
            }
            return nullptr;
        });
    }
}
