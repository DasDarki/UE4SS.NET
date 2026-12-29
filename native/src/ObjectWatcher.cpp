#include "ObjectWatcher.hpp"

#include <atomic>
#include <mutex>
#include <shared_mutex>
#include <vector>

#include <Unreal/CoreUObject/UObject/Class.hpp>
#include <Unreal/FWeakObjectPtr.hpp>
#include <Unreal/Hooks/Hooks.hpp>
#include <Unreal/UObject.hpp>
#include <Unreal/UObjectGlobals.hpp>

#include "Guard.hpp"
#include "LiveObject.hpp"

using namespace RC;
using namespace RC::Unreal;

namespace UE4SSDotNet
{
    namespace
    {
        struct Watch
        {
            int64_t token{};
            UClass* object_class{};
            FWeakObjectPtr handle{};
        };

        struct CreatedObject
        {
            int64_t token{};
            FWeakObjectPtr object{};
        };

        std::shared_mutex watches_mutex{};
        std::vector<Watch> watches{};
        std::atomic<size_t> watch_count{};
        std::mutex created_objects_mutex{};
        std::vector<CreatedObject> created_objects{};
        Hook::GlobalCallbackId construct_callback{Hook::ERROR_ID};

        void on_object_constructed(UObject* object, const FStaticConstructObjectParameters& parameters)
        {
            if (watch_count == 0 || !object || !parameters.Class)
            {
                return;
            }
            if ((static_cast<uint32_t>(parameters.SetFlags) & (RF_ClassDefaultObject | RF_ArchetypeObject)) != 0)
            {
                return;
            }
            const std::shared_lock lock{watches_mutex};
            for (const auto& watch : watches)
            {
                if (const_cast<UClass*>(parameters.Class)->IsChildOf(watch.object_class) && watch.handle.Get(true))
                {
                    const std::scoped_lock created_lock{created_objects_mutex};
                    created_objects.emplace_back(watch.token, FWeakObjectPtr{object});
                }
            }
        }
    }

    int32_t watch_class(void* object_class, int64_t token)
    {
        return guarded_void(STR("Watching a class"), [&] {
            if (construct_callback == Hook::ERROR_ID)
            {
                construct_callback = Hook::RegisterStaticConstructObjectPostCallback(
                        [](auto& call, const FStaticConstructObjectParameters& parameters) {
                            on_object_constructed(call.GetCurrentResolvedReturnValue(), parameters);
                        },
                        {false, true, STR("DotNetHost"), STR("ObjectCreated")});
            }
            const std::unique_lock lock{watches_mutex};
            auto* type = static_cast<UClass*>(object_class);
            watches.emplace_back(token, type, FWeakObjectPtr{static_cast<UObject*>(type)});
            watch_count = watches.size();
        });
    }

    void unwatch_class(int64_t token)
    {
        const std::unique_lock lock{watches_mutex};
        std::erase_if(watches, [token](const Watch& watch) { return watch.token == token; });
        watch_count = watches.size();
    }

    void report_created_objects(void (*callback)(int64_t token, void* object))
    {
        std::vector<CreatedObject> pending{};
        {
            const std::scoped_lock lock{created_objects_mutex};
            pending.swap(created_objects);
        }
        for (const auto& created : pending)
        {
            if (auto* object = find_live_object(created.object))
            {
                callback(created.token, object);
            }
        }
    }

    void stop_watching()
    {
        if (construct_callback != Hook::ERROR_ID)
        {
            Hook::UnregisterCallback(construct_callback);
            construct_callback = Hook::ERROR_ID;
        }
        const std::unique_lock lock{watches_mutex};
        watches.clear();
        watch_count = 0;
    }
}
