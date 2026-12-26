set(TARGET DotNetHost)

add_library(${TARGET} SHARED
    src/ClrHost.cpp
    src/Containers.cpp
    src/Delegates.cpp
    src/Hooks.cpp
    src/NativeApi.cpp
    src/ObjectWatcher.cpp
    src/Reflection.cpp
    src/Values.cpp
    src/dllmain.cpp
)

target_include_directories(${TARGET} PRIVATE src)
target_link_libraries(${TARGET} PRIVATE UE4SS)
set_target_properties(${TARGET} PROPERTIES OUTPUT_NAME main)

add_executable(DotNetHostSmokeTest EXCLUDE_FROM_ALL
    src/ClrHost.cpp
    tests/SmokeTest.cpp
)
target_include_directories(DotNetHostSmokeTest PRIVATE src)
