#pragma once

#include <Unreal/FWeakObjectPtr.hpp>
#include <Unreal/UObject.hpp>
#include <Unreal/UObjectArray.hpp>
#include <Unreal/UnrealVersion.hpp>

namespace UE4SSDotNet
{
    inline bool is_live(const RC::Unreal::UObject* object)
    {
        using namespace RC::Unreal;
        constexpr auto garbage = static_cast<EInternalObjectFlags>(1 << 21);

        const auto* item = object ? FUObjectArray::IndexToObject(object->GetInternalIndex()) : nullptr;
        if (!item || item->IsUnreachable())
        {
            return false;
        }
        const auto is_pending_kill = Version::IsBelow(5, 5) && item->IsPendingKill();
        const auto is_garbage = Version::IsAtLeast(5, 0) && item->HasAnyFlags(garbage);
        return !is_pending_kill && !is_garbage;
    }

    inline RC::Unreal::UObject* find_live_object(const RC::Unreal::FWeakObjectPtr& weak)
    {
        auto* object = weak.Get(true);
        return is_live(object) ? object : nullptr;
    }
}
