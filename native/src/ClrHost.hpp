#pragma once

#ifndef NOMINMAX
#define NOMINMAX
#endif
#include <Windows.h>

#include <cstdint>
#include <filesystem>
#include <string>

namespace UE4SSDotNet
{
    class ClrHost
    {
      public:
        ClrHost() = default;
        ClrHost(const ClrHost&) = delete;
        ClrHost& operator=(const ClrHost&) = delete;

        bool start(const std::filesystem::path& dotnet_root, const std::filesystem::path& runtime_config);

        void* get_unmanaged_method(const std::filesystem::path& assembly, const std::wstring& type_name, const std::wstring& method_name);

        const std::wstring& last_error() const
        {
            return m_last_error;
        }

      private:
        using LoadAssemblyFunction = int(__stdcall*)(const wchar_t*, const wchar_t*, const wchar_t*, const wchar_t*, void*, void**);

        static std::filesystem::path find_host_library(const std::filesystem::path& dotnet_root);

        bool fail(const std::wstring& step, int32_t code);

        LoadAssemblyFunction m_load_assembly{};
        std::wstring m_last_error{};
    };
}
