#include <cstdio>
#include <string>

#include "ClrHost.hpp"
#include "NativeApi.hpp"

using namespace UE4SSDotNet;

namespace
{
    int errors{};

    void log(int32_t level, const wchar_t* message)
    {
        errors += level == 3 ? 1 : 0;
        std::printf("%ls\n", message);
        std::fflush(stdout);
    }

    void* find_object(const wchar_t*)
    {
        return nullptr;
    }
}

int wmain(int argument_count, wchar_t** arguments)
{
    if (argument_count != 2)
    {
        return 2;
    }

    const std::filesystem::path root{arguments[1]};
    ClrHost host{};
    if (!host.start(root / "dotnet", root / "managed" / "UE4SS.NET.runtimeconfig.json"))
    {
        std::printf("%ls\n", host.last_error().c_str());
        return 3;
    }

    using InitializeFunction = int32_t (*)(const NativeApi*, int32_t, ManagedApi*, const wchar_t*);
    const auto initialize = reinterpret_cast<InitializeFunction>(
            host.get_unmanaged_method(root / "managed" / "UE4SS.NET.dll", L"UE4SS.Runtime.Bootstrap, UE4SS.NET", L"Initialize"));
    if (!initialize)
    {
        std::printf("%ls\n", host.last_error().c_str());
        return 4;
    }

    NativeApi native_api{};
    native_api.abi_version = AbiVersion;
    native_api.size = sizeof(NativeApi);
    native_api.log = &log;
    native_api.find_object = &find_object;

    ManagedApi managed_api{};
    const auto mods_directory = (root / "mods").wstring();
    if (!initialize(&native_api, sizeof(ManagedApi), &managed_api, mods_directory.c_str()))
    {
        return 5;
    }

    for (auto tick = 0; tick < 20; ++tick)
    {
        managed_api.tick(0.05F);
        Sleep(50);
    }
    managed_api.shutdown();
    std::printf("Finished with %d errors\n", errors);
    return errors == 0 ? 0 : 6;
}
