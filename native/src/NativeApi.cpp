#include "Containers.hpp"
#include "Delegates.hpp"
#include "Guard.hpp"
#include "Hooks.hpp"
#include "LiveObject.hpp"
#include "NativeApi.hpp"
#include "ObjectWatcher.hpp"
#include "Reflection.hpp"
#include "Values.hpp"

#include <algorithm>
#include <cstring>
#include <vector>

#include <DynamicOutput/DynamicOutput.hpp>
#include <Unreal/CoreUObject/UObject/Class.hpp>
#include <Unreal/CoreUObject/UObject/UnrealType.hpp>
#include <Unreal/FMemory.hpp>
#include <Unreal/FString.hpp>
#include <Unreal/FText.hpp>
#include <Unreal/FWeakObjectPtr.hpp>
#include <Unreal/NameTypes.hpp>
#include <Unreal/UObject.hpp>
#include <Unreal/UObjectGlobals.hpp>

using namespace RC;
using namespace RC::Unreal;

namespace UE4SSDotNet
{
    namespace
    {
        void fill_property_data(FProperty* property, PropertyData& data)
        {
            data = {};
            data.property = property;
            data.flags = static_cast<uint64_t>(property->GetPropertyFlags());
            data.offset = property->GetOffset_Internal();
            data.element_size = property->GetElementSize();
            data.array_dimension = property->GetArrayDim();
            if (auto* bool_property = CastField<FBoolProperty>(property))
            {
                data.bool_byte_offset = bool_property->GetByteOffset();
                data.bool_field_mask = bool_property->GetFieldMask();
                data.bool_byte_mask = bool_property->GetByteMask();
            }
        }

        StringType read_string(StringKind kind, void* source)
        {
            switch (kind)
            {
            case StringKind::ObjectName:
                return static_cast<UObject*>(source)->GetName();
            case StringKind::ObjectPath:
                return static_cast<UObject*>(source)->GetPathName();
            case StringKind::ObjectFullName:
                return static_cast<UObject*>(source)->GetFullName();
            case StringKind::PropertyName:
                return static_cast<FProperty*>(source)->GetName();
            case StringKind::PropertyTypeName:
                return static_cast<FProperty*>(source)->GetClass().GetName();
            case StringKind::StringValue: {
                const auto& value = *static_cast<FString*>(source);
                return value.GetCharArray().Num() > 0 ? StringType{*value} : StringType{};
            }
            case StringKind::NameValue:
                return static_cast<const FName*>(source)->ToString();
            case StringKind::TextValue:
                return static_cast<FText*>(source)->ToString();
            case StringKind::ObjectClassName:
                return static_cast<UObject*>(source)->GetClassPrivate()->GetName();
            }
            return {};
        }

        void log(int32_t level, const wchar_t* message)
        {
            switch (level)
            {
            case 0:
                Output::send<LogLevel::Verbose>(STR("{}\n"), message);
                break;
            case 2:
                Output::send<LogLevel::Warning>(STR("{}\n"), message);
                break;
            case 3:
                Output::send<LogLevel::Error>(STR("{}\n"), message);
                break;
            default:
                Output::send<LogLevel::Normal>(STR("{}\n"), message);
                break;
            }
        }

        void* find_object(const wchar_t* path)
        {
            return guarded<void*>(STR("Finding an object"), nullptr, [&]() -> void* {
                return UObjectGlobals::StaticFindObject<UObject*>(nullptr, nullptr, path);
            });
        }

        void* find_first_of(const wchar_t* class_name)
        {
            return guarded<void*>(STR("Finding an instance"), nullptr, [&]() -> void* {
                auto* first = UObjectGlobals::FindFirstOf(class_name);
                if (!first || is_live(first))
                {
                    return first;
                }
                std::vector<UObject*> objects{};
                UObjectGlobals::FindAllOf(class_name, objects);
                const auto live = std::ranges::find_if(objects, [](const UObject* object) { return is_live(object); });
                return live != objects.end() ? *live : nullptr;
            });
        }

        void find_all_of(const wchar_t* class_name, ObjectVisitor visitor, void* state)
        {
            guarded_void(STR("Finding all instances"), [&] {
                std::vector<UObject*> objects{};
                UObjectGlobals::FindAllOf(class_name, objects);
                for (auto* object : objects)
                {
                    if (is_live(object))
                    {
                        visitor(object, state);
                    }
                }
            });
        }

        ObjectHandle get_handle(void* object)
        {
            return guarded<ObjectHandle>(STR("Creating an object handle"), {-1, 0}, [&]() -> ObjectHandle {
                const FWeakObjectPtr weak{static_cast<UObject*>(object)};
                return {weak.ObjectIndex, weak.ObjectSerialNumber};
            });
        }

        void* resolve_handle(ObjectHandle handle)
        {
            FWeakObjectPtr weak{};
            weak.Set(handle.index, handle.serial_number);
            return find_live_object(weak);
        }

        int32_t get_string(StringKind kind, void* source, wchar_t* buffer, int32_t capacity)
        {
            return guarded<int32_t>(STR("Reading a string"), -1, [&]() -> int32_t {
                const auto text = read_string(kind, source);
                const auto length = static_cast<int32_t>(text.size());
                if (length <= capacity)
                {
                    std::memcpy(buffer, text.data(), text.size() * sizeof(wchar_t));
                }
                return length;
            });
        }

        int32_t set_string(StringKind kind, void* destination, const wchar_t* value)
        {
            return guarded<int32_t>(STR("Writing a string"), 0, [&]() -> int32_t {
                switch (kind)
                {
                case StringKind::StringValue:
                    *static_cast<FString*>(destination) = FString{value};
                    return 1;
                case StringKind::NameValue:
                    *static_cast<FName*>(destination) = FName{value, FNAME_Add};
                    return 1;
                case StringKind::TextValue:
                    *static_cast<FText*>(destination) = FText{value};
                    return 1;
                default:
                    return 0;
                }
            });
        }

        void* get_class(void* object)
        {
            return static_cast<UObject*>(object)->GetClassPrivate();
        }

        int32_t is_a(void* object, void* object_class)
        {
            return static_cast<UObject*>(object)->IsA(static_cast<UClass*>(object_class)) ? 1 : 0;
        }

        void* find_function(void* object, const wchar_t* name)
        {
            return guarded<void*>(STR("Finding a function"), nullptr, [&]() -> void* {
                return static_cast<UObject*>(object)->GetFunctionByNameInChain(name);
            });
        }

        int32_t find_property(void* structure, const wchar_t* name, PropertyData* data)
        {
            return guarded<int32_t>(STR("Finding a property"), 0, [&]() -> int32_t {
                const FName property_name{name, FNAME_Find};
                for (auto* property : TFieldRange<FProperty>(static_cast<UStruct*>(structure), EFieldIterationFlags::IncludeAll))
                {
                    if (property->GetFName() == property_name)
                    {
                        fill_property_data(property, *data);
                        return 1;
                    }
                }
                return 0;
            });
        }

        void visit_properties(void* structure, int32_t include_super, PropertyVisitor visitor, void* state)
        {
            guarded_void(STR("Listing properties"), [&] {
                for (auto* property : TFieldRange<FProperty>(static_cast<UStruct*>(structure), include_super ? EFieldIterationFlags::IncludeAll : EFieldIterationFlags::IncludeDeprecated))
                {
                    visitor(property, state);
                }
            });
        }

        int32_t get_property(void* property, PropertyData* data)
        {
            return guarded<int32_t>(STR("Reading a property layout"), 0, [&]() -> int32_t {
                fill_property_data(static_cast<FProperty*>(property), *data);
                return 1;
            });
        }

        int32_t get_parameters_size(void* function)
        {
            return static_cast<UFunction*>(function)->GetParmsSize();
        }

        void initialize_parameters(void* function, void* parameters)
        {
            guarded_void(STR("Initializing parameters"), [&] {
                for (auto* property : TFieldRange<FProperty>(static_cast<UFunction*>(function), EFieldIterationFlags::IncludeDeprecated))
                {
                    if (property->HasAnyPropertyFlags(CPF_Parm))
                    {
                        property->InitializeValue_InContainer(parameters);
                    }
                }
            });
        }

        void destroy_parameters(void* function, void* parameters)
        {
            guarded_void(STR("Destroying parameters"), [&] {
                for (auto* property : TFieldRange<FProperty>(static_cast<UFunction*>(function), EFieldIterationFlags::IncludeDeprecated))
                {
                    if (property->HasAnyPropertyFlags(CPF_Parm))
                    {
                        property->DestroyValue_InContainer(parameters);
                    }
                }
            });
        }

        void* reallocate_memory(void* memory, int64_t size)
        {
            return guarded<void*>(STR("Allocating memory"), nullptr, [&]() -> void* {
                return (*GMalloc)->Realloc(memory, static_cast<SIZE_T>(size));
            });
        }

        int32_t process_event(void* object, void* function, void* parameters)
        {
            return guarded<int32_t>(STR("Calling a function"), 0, [&]() -> int32_t {
                static_cast<UObject*>(object)->ProcessEvent(static_cast<UFunction*>(function), parameters);
                return 1;
            });
        }

    }

    const NativeApi& get_native_api()
    {
        static constexpr NativeApi api{
                AbiVersion,
                sizeof(NativeApi),
                &log,
                &find_object,
                &find_first_of,
                &find_all_of,
                &get_handle,
                &resolve_handle,
                &get_string,
                &set_string,
                &get_class,
                &is_a,
                &find_function,
                &find_property,
                &visit_properties,
                &get_property,
                &get_parameters_size,
                &initialize_parameters,
                &destroy_parameters,
                &process_event,
                &get_hook_argument,
                &register_hook,
                &unregister_hook,
                &skip_original,
                &get_outer,
                &get_super,
                &get_default_object,
                &construct_object,
                &get_type,
                &visit_types,
                &visit_functions,
                &visit_enumeration,
                &get_property_link,
                &initialize_value,
                &destroy_value,
                &copy_value,
                &initialize_structure,
                &destroy_structure,
                &copy_structure,
                &export_text,
                &import_text,
                &array_resize,
                &array_insert,
                &array_remove,
                &container_count,
                &container_capacity,
                &container_element,
                &container_value,
                &container_find,
                &container_add,
                &container_remove,
                &container_clear,
                &watch_class,
                &unwatch_class,
                &create_receiver,
                &release_receiver,
                &bind_delegate,
                &unbind_delegate,
                &reallocate_memory,
        };
        return api;
    }
}
