#define NOMINMAX
#include <Windows.h>

#include <atomic>
#include <filesystem>

#include <DynamicOutput/DynamicOutput.hpp>
#include <Mod/CppUserModBase.hpp>
#include <Unreal/Hooks/Hooks.hpp>
#include <Unreal/UEngine.hpp>

#include "ClrHost.hpp"
#include "Delegates.hpp"
#include "Hooks.hpp"
#include "NativeApi.hpp"
#include "ObjectWatcher.hpp"

using namespace RC;

namespace UE4SSDotNet
{
    namespace
    {
        using InitializeFunction = int32_t (*)(const NativeApi*, int32_t, ManagedApi*, const wchar_t*);

        InitializeFunction initialize_managed{};

        std::filesystem::path get_module_path()
        {
            HMODULE module{};
            GetModuleHandleExW(GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS | GET_MODULE_HANDLE_EX_FLAG_PIN,
                               reinterpret_cast<LPCWSTR>(&get_module_path),
                               &module);
            wchar_t path[32768]{};
            GetModuleFileNameW(module, path, 32768);
            return path;
        }

        bool load_managed_entry_point(const std::filesystem::path& root)
        {
            if (initialize_managed)
            {
                return true;
            }

            static ClrHost clr_host{};
            const auto assembly = root / "managed" / "UE4SS.NET.dll";
            const auto runtime_config = root / "managed" / "UE4SS.NET.runtimeconfig.json";
            if (!clr_host.start(root / "dotnet", runtime_config))
            {
                Output::send<LogLevel::Error>(STR("[.NET] {}\n"), clr_host.last_error());
                return false;
            }

            initialize_managed = reinterpret_cast<InitializeFunction>(
                    clr_host.get_unmanaged_method(assembly, L"UE4SS.Runtime.Bootstrap, UE4SS.NET", L"Initialize"));
            if (!initialize_managed)
            {
                Output::send<LogLevel::Error>(STR("[.NET] {}\n"), clr_host.last_error());
            }
            return initialize_managed != nullptr;
        }
    }

    class DotNetHost : public CppUserModBase
    {
      public:
        DotNetHost()
        {
            ModName = STR("DotNetHost");
            ModVersion = STR("0.3.0");
            ModDescription = STR("Runs C# mods on CoreCLR");
            ModAuthors = STR("DasDarki");
        }

        ~DotNetHost() override
        {
            m_running = false;
            if (m_tick_callback != Unreal::Hook::ERROR_ID)
            {
                Unreal::Hook::UnregisterCallback(m_tick_callback);
            }
            set_hook_callback(nullptr);
            set_delegate_callback(nullptr);
            if (m_managed_api.shutdown)
            {
                m_managed_api.shutdown();
            }
            unregister_all_hooks();
            stop_watching();
            release_all_receivers();
        }

        auto on_unreal_init() -> void override
        {
            const auto root = get_module_path().parent_path().parent_path();
            if (!load_managed_entry_point(root))
            {
                return;
            }

            if (!Unreal::UEngine::TickInternal.is_ready())
            {
                Output::send<LogLevel::Error>(STR("[.NET] UEngine::Tick is not available, C# mods cannot run\n"));
                return;
            }

            const auto mods_directory = (root / "mods").wstring();
            if (!initialize_managed(&get_native_api(), sizeof(ManagedApi), &m_managed_api, mods_directory.c_str()))
            {
                Output::send<LogLevel::Error>(STR("[.NET] The managed runtime rejected the native host\n"));
                return;
            }

            set_hook_callback(m_managed_api.hook);
            set_delegate_callback(m_managed_api.delegate_invoked);
            m_running = true;
            m_tick_callback = Unreal::Hook::RegisterEngineTickPreCallback(
                    [this](auto&, Unreal::UEngine*, float delta_seconds, bool) {
                        if (m_running)
                        {
                            report_created_objects(m_managed_api.object_created);
                            m_managed_api.tick(delta_seconds);
                        }
                    },
                    {false, true, STR("DotNetHost"), STR("Tick")});
        }

      private:
        ManagedApi m_managed_api{};
        std::atomic<bool> m_running{};
        Unreal::Hook::GlobalCallbackId m_tick_callback{Unreal::Hook::ERROR_ID};
    };
}

extern "C"
{
    __declspec(dllexport) CppUserModBase* start_mod()
    {
        return new UE4SSDotNet::DotNetHost();
    }

    __declspec(dllexport) void uninstall_mod(CppUserModBase* mod)
    {
        delete mod;
    }
}
