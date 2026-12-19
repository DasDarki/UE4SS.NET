#pragma once

#include <cstdint>
#include <exception>

#include <DynamicOutput/DynamicOutput.hpp>
#include <Helpers/String.hpp>

namespace UE4SSDotNet
{
    template <typename Result, typename Callable>
    Result guarded(const wchar_t* operation, Result fallback, Callable&& callable)
    {
        using namespace RC;
        try
        {
            return callable();
        }
        catch (const std::exception& exception)
        {
            Output::send<LogLevel::Error>(STR("[.NET] {} failed: {}\n"), operation, ensure_str(exception.what()));
        }
        catch (...)
        {
            Output::send<LogLevel::Error>(STR("[.NET] {} failed with an unknown exception\n"), operation);
        }
        return fallback;
    }

    template <typename Callable>
    int32_t guarded_void(const wchar_t* operation, Callable&& callable)
    {
        return guarded<int32_t>(operation, 0, [&] {
            callable();
            return 1;
        });
    }
}
