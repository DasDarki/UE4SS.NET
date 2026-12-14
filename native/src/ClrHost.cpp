#include "ClrHost.hpp"

#include <algorithm>
#include <array>
#include <cwchar>
#include <system_error>

namespace UE4SSDotNet
{
    namespace
    {
        using HostHandle = void*;

        struct InitializeParameters
        {
            size_t size;
            const wchar_t* host_path;
            const wchar_t* dotnet_root;
        };

        using ErrorWriterFunction = void(__cdecl*)(const wchar_t*);
        using SetErrorWriterFunction = ErrorWriterFunction(__cdecl*)(ErrorWriterFunction);
        using InitializeFunction = int32_t(__cdecl*)(const wchar_t*, const InitializeParameters*, HostHandle*);
        using GetDelegateFunction = int32_t(__cdecl*)(HostHandle, int32_t, void**);
        using CloseFunction = int32_t(__cdecl*)(HostHandle);

        constexpr int32_t LoadAssemblyAndGetFunctionPointerDelegate = 5;

        std::wstring host_messages{};

        void __cdecl collect_host_message(const wchar_t* message)
        {
            host_messages += message;
            host_messages += L'\n';
        }

        std::array<int, 3> parse_version(const std::wstring& text)
        {
            std::array<int, 3> version{};
            swscanf_s(text.c_str(), L"%d.%d.%d", &version[0], &version[1], &version[2]);
            return version;
        }
    }

    bool ClrHost::fail(const std::wstring& step, int32_t code)
    {
        wchar_t code_text[16]{};
        swprintf_s(code_text, L"0x%08X", static_cast<uint32_t>(code));
        m_last_error = step + L" failed with " + code_text;
        if (!host_messages.empty())
        {
            m_last_error += L"\n" + host_messages;
            host_messages.clear();
        }
        return false;
    }

    std::filesystem::path ClrHost::find_host_library(const std::filesystem::path& dotnet_root)
    {
        std::filesystem::path newest{};
        std::array<int, 3> newest_version{};
        std::error_code error{};
        for (const auto& entry : std::filesystem::directory_iterator(dotnet_root / "host" / "fxr", error))
        {
            const auto candidate = entry.path() / "hostfxr.dll";
            const auto version = parse_version(entry.path().filename().wstring());
            if (std::filesystem::exists(candidate, error) && (newest.empty() || version > newest_version))
            {
                newest = candidate;
                newest_version = version;
            }
        }
        return newest;
    }

    bool ClrHost::start(const std::filesystem::path& dotnet_root, const std::filesystem::path& runtime_config)
    {
        const auto library_path = find_host_library(dotnet_root);
        if (library_path.empty())
        {
            m_last_error = L"No hostfxr.dll found below " + dotnet_root.wstring();
            return false;
        }

        const auto library = LoadLibraryW(library_path.c_str());
        if (!library)
        {
            return fail(L"Loading hostfxr.dll", static_cast<int32_t>(GetLastError()));
        }

        const auto set_error_writer = reinterpret_cast<SetErrorWriterFunction>(GetProcAddress(library, "hostfxr_set_error_writer"));
        const auto initialize = reinterpret_cast<InitializeFunction>(GetProcAddress(library, "hostfxr_initialize_for_runtime_config"));
        const auto get_delegate = reinterpret_cast<GetDelegateFunction>(GetProcAddress(library, "hostfxr_get_runtime_delegate"));
        const auto close = reinterpret_cast<CloseFunction>(GetProcAddress(library, "hostfxr_close"));
        if (!set_error_writer || !initialize || !get_delegate || !close)
        {
            m_last_error = L"hostfxr.dll does not export the expected functions";
            return false;
        }

        set_error_writer(&collect_host_message);

        wchar_t executable_path[MAX_PATH]{};
        GetModuleFileNameW(nullptr, executable_path, MAX_PATH);
        const auto dotnet_root_text = std::filesystem::path{dotnet_root}.make_preferred().wstring();
        const auto runtime_config_text = std::filesystem::path{runtime_config}.make_preferred().wstring();
        const InitializeParameters parameters{sizeof(InitializeParameters), executable_path, dotnet_root_text.c_str()};

        HostHandle context{};
        const auto initialize_result = initialize(runtime_config_text.c_str(), &parameters, &context);
        if (initialize_result < 0 || !context)
        {
            if (context)
            {
                close(context);
            }
            return fail(L"Initializing the .NET runtime", initialize_result);
        }

        void* load_assembly{};
        const auto delegate_result = get_delegate(context, LoadAssemblyAndGetFunctionPointerDelegate, &load_assembly);
        close(context);
        if (delegate_result < 0 || !load_assembly)
        {
            return fail(L"Starting the .NET runtime", delegate_result);
        }

        m_load_assembly = reinterpret_cast<LoadAssemblyFunction>(load_assembly);
        return true;
    }

    void* ClrHost::get_unmanaged_method(const std::filesystem::path& assembly, const std::wstring& type_name, const std::wstring& method_name)
    {
        const auto unmanaged_callers_only = reinterpret_cast<const wchar_t*>(static_cast<intptr_t>(-1));
        const auto assembly_text = std::filesystem::path{assembly}.make_preferred().wstring();
        void* method{};
        const auto result = m_load_assembly(assembly_text.c_str(), type_name.c_str(), method_name.c_str(), unmanaged_callers_only, nullptr, &method);
        if (result < 0)
        {
            fail(L"Resolving " + type_name + L"." + method_name, result);
            return nullptr;
        }
        return method;
    }
}
