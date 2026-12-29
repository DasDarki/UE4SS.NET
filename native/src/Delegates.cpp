#include "Delegates.hpp"

#include <array>
#include <atomic>
#include <cstring>
#include <mutex>
#include <shared_mutex>
#include <stdexcept>
#include <unordered_map>

#include <Unreal/CoreUObject/UObject/Class.hpp>
#include <Unreal/CoreUObject/UObject/UnrealType.hpp>
#include <Unreal/FWeakObjectPtr.hpp>
#include <Unreal/NameTypes.hpp>
#include <Unreal/UObject.hpp>
#include <Unreal/UObjectGlobals.hpp>

#include "Guard.hpp"

using namespace RC;
using namespace RC::Unreal;

namespace UE4SSDotNet
{
    namespace
    {
        constexpr size_t MethodCount = 128;
        constexpr auto ReceiverClass = STR("/Script/Engine.SaveGame");
        constexpr auto ReceiverFunction = STR("ExecuteUbergraph");

        struct Receiver
        {
            int64_t token{};
            FWeakObjectPtr object{};
            FWeakObjectPtr keeper{};
        };

        std::shared_mutex receivers_mutex{};
        std::unordered_map<UObject*, Receiver> receivers{};
        std::atomic<void (*)(int64_t, void*)> delegate_callback{};
        std::array<void*, MethodCount + 1> receiver_methods{};
        void** original_methods{};

        void**& methods_of(UObject* object)
        {
            return *reinterpret_cast<void***>(object);
        }

        void process_receiver_event(UObject* object, UFunction*, void* parameters)
        {
            int64_t token{};
            {
                const std::shared_lock lock{receivers_mutex};
                const auto iterator = receivers.find(object);
                if (iterator == receivers.end())
                {
                    return;
                }
                token = iterator->second.token;
            }
            if (const auto callback = delegate_callback.load())
            {
                callback(token, parameters);
            }
        }

        void prepare_methods(UObject* object)
        {
            if (original_methods)
            {
                return;
            }
            const auto offset = UObject::VTableLayoutMap.find(STR("ProcessEvent"));
            if (offset == UObject::VTableLayoutMap.end() || offset->second / sizeof(void*) >= MethodCount)
            {
                throw std::runtime_error{"UObject::ProcessEvent is not available"};
            }
            original_methods = methods_of(object);
            std::memcpy(receiver_methods.data(), original_methods - 1, sizeof(receiver_methods));
            receiver_methods[1 + offset->second / sizeof(void*)] = reinterpret_cast<void*>(&process_receiver_event);
        }

        TArray<UObject*>& get_kept_objects(UObject* keeper)
        {
            auto* objects = keeper->GetValuePtrByPropertyNameInChain<TArray<UObject*>>(STR("ReferencedObjects"));
            if (!objects)
            {
                throw std::runtime_error{"The game instance cannot keep objects alive"};
            }
            return *objects;
        }

        void restore(const Receiver& receiver)
        {
            auto* object = receiver.object.Get(true);
            if (!object)
            {
                return;
            }
            methods_of(object) = original_methods;
            if (auto* keeper = receiver.keeper.Get(true))
            {
                auto& objects = get_kept_objects(keeper);
                for (auto index = objects.Num() - 1; index >= 0; --index)
                {
                    if (objects[index] == object)
                    {
                        objects.RemoveAt(index);
                    }
                }
            }
        }

        FScriptDelegate make_delegate(void* receiver)
        {
            FScriptDelegate result{};
            result.BindUFunction(static_cast<UObject*>(receiver), FName(ReceiverFunction, FNAME_Add));
            return result;
        }
    }

    void* create_receiver(int64_t token)
    {
        return guarded<void*>(STR("Creating a delegate receiver"), nullptr, [&]() -> void* {
            auto* keeper = UObjectGlobals::FindFirstOf(STR("GameInstance"));
            auto* type = UObjectGlobals::StaticFindObject<UClass*>(nullptr, nullptr, ReceiverClass);
            if (!keeper || !type)
            {
                throw std::runtime_error{"The game instance does not exist yet"};
            }
            auto& objects = get_kept_objects(keeper);
            FStaticConstructObjectParameters parameters{type, keeper};
            auto* object = UObjectGlobals::StaticConstructObject<UObject*>(parameters);
            if (!object)
            {
                throw std::runtime_error{"The receiver could not be constructed"};
            }
            prepare_methods(object);
            objects.Add(object);
            {
                const std::unique_lock lock{receivers_mutex};
                receivers[object] = {token, FWeakObjectPtr{object}, FWeakObjectPtr{keeper}};
            }
            methods_of(object) = receiver_methods.data() + 1;
            return object;
        });
    }

    void release_receiver(void* receiver)
    {
        guarded_void(STR("Releasing a delegate receiver"), [&] {
            Receiver released{};
            {
                const std::unique_lock lock{receivers_mutex};
                const auto iterator = receivers.find(static_cast<UObject*>(receiver));
                if (iterator == receivers.end())
                {
                    return;
                }
                released = iterator->second;
                receivers.erase(iterator);
            }
            restore(released);
        });
    }

    int32_t bind_delegate(void* property, void* owner, void* address, void* receiver)
    {
        return guarded_void(STR("Binding a delegate"), [&] {
            const auto script_delegate = make_delegate(receiver);
            if (CastField<FDelegateProperty>(static_cast<FProperty*>(property)))
            {
                *static_cast<FScriptDelegate*>(address) = script_delegate;
                return;
            }
            auto* multicast = CastField<FMulticastDelegateProperty>(static_cast<FProperty*>(property));
            if (!multicast)
            {
                throw std::runtime_error{"The property is not a delegate"};
            }
            multicast->AddDelegate(script_delegate, static_cast<UObject*>(owner), address);
        });
    }

    int32_t unbind_delegate(void* property, void* owner, void* address, void* receiver)
    {
        return guarded_void(STR("Unbinding a delegate"), [&] {
            const auto script_delegate = make_delegate(receiver);
            if (CastField<FDelegateProperty>(static_cast<FProperty*>(property)))
            {
                auto& current = *static_cast<FScriptDelegate*>(address);
                if (current.IsBoundToObjectEvenIfUnreachable(receiver))
                {
                    current.Unbind();
                }
                return;
            }
            if (auto* multicast = CastField<FMulticastDelegateProperty>(static_cast<FProperty*>(property)))
            {
                multicast->RemoveDelegate(script_delegate, static_cast<UObject*>(owner), address);
            }
        });
    }

    void set_delegate_callback(void (*callback)(int64_t token, void* parameters))
    {
        delegate_callback = callback;
    }

    void release_all_receivers()
    {
        std::unordered_map<UObject*, Receiver> released{};
        {
            const std::unique_lock lock{receivers_mutex};
            released.swap(receivers);
        }
        for (const auto& [object, receiver] : released)
        {
            guarded_void(STR("Releasing a delegate receiver"), [&] { restore(receiver); });
        }
    }
}
