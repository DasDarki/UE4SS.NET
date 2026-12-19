#include "Values.hpp"

#include <cstring>

#include <Unreal/CoreUObject/UObject/Class.hpp>
#include <Unreal/CoreUObject/UObject/UnrealType.hpp>
#include <Unreal/FString.hpp>

#include "Guard.hpp"

using namespace RC;
using namespace RC::Unreal;

namespace UE4SSDotNet
{
    int32_t initialize_value(void* property, void* address)
    {
        return guarded_void(STR("Initializing a value"), [&] {
            static_cast<FProperty*>(property)->InitializeValue(address);
        });
    }

    void destroy_value(void* property, void* address)
    {
        guarded_void(STR("Destroying a value"), [&] {
            static_cast<FProperty*>(property)->DestroyValue(address);
        });
    }

    int32_t copy_value(void* property, void* destination, const void* source)
    {
        return guarded_void(STR("Copying a value"), [&] {
            static_cast<FProperty*>(property)->CopyCompleteValue(destination, source);
        });
    }

    int32_t initialize_structure(void* source, void* address)
    {
        return guarded_void(STR("Initializing a structure"), [&] {
            auto* structure = static_cast<UScriptStruct*>(source);
            std::memset(address, 0, static_cast<size_t>(structure->GetPropertiesSize()));
            if (auto* operations = structure->GetCppStructOps())
            {
                if (!structure->HasAnyStructFlags(STRUCT_ZeroConstructor))
                {
                    operations->Construct(address);
                }
                return;
            }
            for (auto* property : TFieldRange<FProperty>(structure, EFieldIterationFlags::IncludeAll))
            {
                property->InitializeValue_InContainer(address);
            }
        });
    }

    void destroy_structure(void* source, void* address)
    {
        guarded_void(STR("Destroying a structure"), [&] {
            auto* structure = static_cast<UScriptStruct*>(source);
            if (structure->HasAnyStructFlags(static_cast<EStructFlags>(STRUCT_IsPlainOldData | STRUCT_NoDestructor)))
            {
                return;
            }
            if (auto* operations = structure->GetCppStructOps())
            {
                operations->Destruct(address);
                return;
            }
            for (auto* property : TFieldRange<FProperty>(structure, EFieldIterationFlags::IncludeAll))
            {
                property->DestroyValue_InContainer(address);
            }
        });
    }

    int32_t copy_structure(void* structure, void* destination, const void* source)
    {
        return guarded_void(STR("Copying a structure"), [&] {
            static_cast<UScriptStruct*>(structure)->CopyScriptStruct(destination, source);
        });
    }

    int32_t export_text(void* property, void* address, wchar_t* buffer, int32_t capacity)
    {
        return guarded<int32_t>(STR("Exporting a value"), -1, [&]() -> int32_t {
            FString text{};
            static_cast<FProperty*>(property)->ExportTextItem(text, address, nullptr, nullptr, 0);
            const auto length = text.GetCharArray().Num() > 0 ? text.GetCharArray().Num() - 1 : 0;
            if (length <= capacity)
            {
                std::memcpy(buffer, *text, static_cast<size_t>(length) * sizeof(wchar_t));
            }
            return length;
        });
    }

    int32_t import_text(void* property, void* address, const wchar_t* text)
    {
        return guarded<int32_t>(STR("Importing a value"), 0, [&]() -> int32_t {
            return static_cast<FProperty*>(property)->ImportText(text, address, 0, nullptr, nullptr) ? 1 : 0;
        });
    }
}
