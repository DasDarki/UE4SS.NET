cmake_minimum_required(VERSION 3.22)
project(UE4SSDotNet)

set(CMAKE_CXX_SCAN_FOR_MODULES OFF)
set(UE4SS_CHECKOUT "${CMAKE_CURRENT_SOURCE_DIR}/../RE-UE4SS" CACHE PATH "Path to the RE-UE4SS checkout")

add_subdirectory("${UE4SS_CHECKOUT}" RE-UE4SS)
add_subdirectory(native)
