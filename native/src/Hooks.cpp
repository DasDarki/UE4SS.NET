#include "Hooks.hpp"

#include <algorithm>
#include <atomic>
#include <memory>
#include <mutex>
#include <shared_mutex>
#include <unordered_map>
#include <utility>
#include <vector>

#include <Unreal/CoreUObject/UObject/Class.hpp>
#include <Unreal/CoreUObject/UObject/UnrealType.hpp>
#include <Unreal/FFrame.hpp>
#include <Unreal/FWeakObjectPtr.hpp>
#include <Unreal/Hooks/Hooks.hpp>
#include <Unreal/UObject.hpp>
#include <Unreal/UObjectGlobals.hpp>

#include "Guard.hpp"

using namespace RC;
using namespace RC::Unreal;

namespace UE4SSDotNet
{
    namespace
    {
        struct HookRecord
        {
            int64_t token{};
            FWeakObjectPtr function{};
            UFunction* address{};
            std::pair<int, int> ids{};
            bool uses_script_dispatcher{};
            std::atomic<bool> active{true};
        };

        std::unordered_map<int64_t, std::unique_ptr<HookRecord>> hook_records{};
        std::vector<std::unique_ptr<HookRecord>> retired_hook_records{};
        std::atomic<void (*)(int64_t, int32_t, const HookFrame*)> hook_callback{};

        std::shared_mutex script_hooks_mutex{};
        std::unordered_map<UFunction*, std::vector<HookRecord*>> script_hooks{};
        std::atomic<size_t> script_hook_count{};
        Hook::GlobalCallbackId script_pre_callback{Hook::ERROR_ID};
        Hook::GlobalCallbackId script_post_callback{Hook::ERROR_ID};

        std::shared_mutex native_functions_mutex{};
        std::unordered_map<UFunction*, UnrealScriptFunction> native_functions{};

        thread_local std::vector<const FFrame*> skipped_frames{};

        bool take_skipped_frame(const FFrame* frame)
        {
            const auto iterator = std::find(skipped_frames.begin(), skipped_frames.end(), frame);
            if (iterator == skipped_frames.end())
            {
                return false;
            }
            skipped_frames.erase(iterator);
            return true;
        }

        UnrealScriptFunction find_native_function(UFunction* function)
        {
            const std::shared_lock lock{native_functions_mutex};
            const auto iterator = native_functions.find(function);
            return iterator == native_functions.end() ? nullptr : iterator->second;
        }

        void call_native_function(UObject* context, FFrame& stack, void* result)
        {
            if (take_skipped_frame(&stack))
            {
                return;
            }
            auto original = find_native_function(stack.CurrentNativeFunction());
            if (!original)
            {
                original = find_native_function(stack.Node());
            }
            if (!original && stack.Code())
            {
                original = find_native_function(*reinterpret_cast<UFunction**>(stack.Code() - sizeof(uint64)));
            }
            if (!original)
            {
                Output::send<LogLevel::Error>(STR("[.NET] A hooked native function was called without a known original\n"));
                return;
            }
            original(context, stack, result);
        }

        void make_skippable(UFunction* function)
        {
            const std::unique_lock lock{native_functions_mutex};
            if (Internal::GetHookedFunctionsMap().contains(function))
            {
                return;
            }
            const auto original = function->GetFuncPtr();
            if (original != &call_native_function)
            {
                native_functions[function] = original;
                function->SetFuncPtr(&call_native_function);
            }
        }

        void fire_hook(HookRecord* record, int32_t phase, UObject* context, FFrame& stack, void* result)
        {
            const auto callback = hook_callback.load();
            if (!callback || !record->active)
            {
                return;
            }
            auto* function = record->function.Get(true);
            if (!function)
            {
                return;
            }
            const HookFrame frame{context, function, &stack, result};
            callback(record->token, phase, &frame);
        }

        void fire_script_hooks(int32_t phase, UObject* context, FFrame& stack, void* result)
        {
            if (script_hook_count == 0)
            {
                return;
            }
            std::vector<HookRecord*> records{};
            {
                const std::shared_lock lock{script_hooks_mutex};
                const auto iterator = script_hooks.find(stack.Node());
                if (iterator == script_hooks.end())
                {
                    return;
                }
                records = iterator->second;
            }
            for (auto* record : records)
            {
                fire_hook(record, phase, context, stack, result);
            }
        }

        void install_script_dispatcher()
        {
            if (script_pre_callback != Hook::ERROR_ID)
            {
                return;
            }
            script_pre_callback = Hook::RegisterProcessLocalScriptFunctionPreCallback(
                    [](auto& call, UObject* context, FFrame& stack, void* result) {
                        fire_script_hooks(0, context, stack, result);
                        if (take_skipped_frame(&stack))
                        {
                            call.PreventOriginalFunctionCall();
                        }
                    },
                    {false, false, STR("DotNetHost"), STR("ScriptHookBefore")});
            script_post_callback = Hook::RegisterProcessLocalScriptFunctionPostCallback(
                    [](auto&, UObject* context, FFrame& stack, void* result) {
                        fire_script_hooks(1, context, stack, result);
                    },
                    {false, false, STR("DotNetHost"), STR("ScriptHookAfter")});
        }

        void remove_script_dispatcher()
        {
            if (script_pre_callback != Hook::ERROR_ID)
            {
                Hook::UnregisterCallback(script_pre_callback);
                Hook::UnregisterCallback(script_post_callback);
                script_pre_callback = Hook::ERROR_ID;
                script_post_callback = Hook::ERROR_ID;
            }
        }
    }

    void* get_hook_argument(void* stack, void* property)
    {
        auto& frame = *static_cast<FFrame*>(stack);
        auto* argument = static_cast<FProperty*>(property);
        if (argument->HasAnyPropertyFlags(CPF_OutParm))
        {
            for (auto* out = frame.OutParms(); out; out = out->NextOutParm)
            {
                if (out->Property == argument)
                {
                    return out->PropAddr;
                }
            }
        }
        auto* locals = frame.Locals();
        return locals ? locals + argument->GetOffset_Internal() : nullptr;
    }

    int32_t register_hook(void* target, int64_t token)
    {
        return guarded_void(STR("Registering a hook"), [&] {
            auto* function = static_cast<UFunction*>(target);
            auto record = std::make_unique<HookRecord>();
            auto* record_pointer = record.get();
            record->token = token;
            record->function = static_cast<UObject*>(function);
            record->address = function;
            const auto is_native = function->HasAnyFunctionFlags(FUNC_Native);
            record->uses_script_dispatcher = !is_native && UObject::ProcessLocalScriptFunctionInternal.is_ready();
            if (record->uses_script_dispatcher)
            {
                install_script_dispatcher();
                const std::unique_lock lock{script_hooks_mutex};
                script_hooks[function].emplace_back(record_pointer);
                ++script_hook_count;
            }
            else
            {
                if (is_native)
                {
                    make_skippable(function);
                }
                record->ids = UObjectGlobals::RegisterHook(
                        function,
                        [record_pointer](UnrealScriptFunctionCallableContext& context, void*) {
                            fire_hook(record_pointer, 0, context.Context, context.TheStack, context.RESULT_DECL);
                        },
                        [record_pointer](UnrealScriptFunctionCallableContext& context, void*) {
                            fire_hook(record_pointer, 1, context.Context, context.TheStack, context.RESULT_DECL);
                        },
                        nullptr);
            }
            hook_records.emplace(token, std::move(record));
        });
    }

    void unregister_hook(int64_t token)
    {
        const auto iterator = hook_records.find(token);
        if (iterator == hook_records.end())
        {
            return;
        }
        auto record = std::move(iterator->second);
        hook_records.erase(iterator);
        record->active = false;
        guarded_void(STR("Unregistering a hook"), [&] {
            if (record->uses_script_dispatcher)
            {
                const std::unique_lock lock{script_hooks_mutex};
                auto& records = script_hooks[record->address];
                std::erase(records, record.get());
                if (records.empty())
                {
                    script_hooks.erase(record->address);
                }
                --script_hook_count;
            }
            else if (auto* function = record->function.Get(true))
            {
                UObjectGlobals::UnregisterHook(static_cast<UFunction*>(function), record->ids);
            }
        });
        retired_hook_records.emplace_back(std::move(record));
    }

    int32_t skip_original(void* stack)
    {
        auto* frame = static_cast<FFrame*>(stack);
        auto* function = frame->CurrentNativeFunction() ? frame->CurrentNativeFunction() : frame->Node();
        const auto is_native = find_native_function(function) || find_native_function(frame->Node());
        const auto is_script = !frame->Node()->HasAnyFunctionFlags(FUNC_Native) && script_pre_callback != Hook::ERROR_ID;
        if (is_native ? frame->Code() != nullptr : !is_script)
        {
            return 0;
        }
        if (std::find(skipped_frames.begin(), skipped_frames.end(), frame) == skipped_frames.end())
        {
            skipped_frames.emplace_back(frame);
        }
        return 1;
    }

    void set_hook_callback(void (*callback)(int64_t token, int32_t phase, const HookFrame* frame))
    {
        hook_callback = callback;
    }

    void unregister_all_hooks()
    {
        while (!hook_records.empty())
        {
            unregister_hook(hook_records.begin()->first);
        }
        remove_script_dispatcher();
    }
}
