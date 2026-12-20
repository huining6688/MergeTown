cmake_minimum_required(VERSION 3.16)

project(MergeTownServer LANGUAGES CXX)

set(CMAKE_CXX_STANDARD 17)
set(CMAKE_CXX_STANDARD_REQUIRED ON)
set(CMAKE_CXX_EXTENSIONS OFF)

add_subdirectory(src/domain)
add_subdirectory(src/protocol)

add_executable(merge_town_board_50_steps tools/board_50_steps.cpp)
target_link_libraries(merge_town_board_50_steps PRIVATE merge_town_domain)
target_compile_options(merge_town_board_50_steps PRIVATE -Wall -Wextra)

option(MERGE_TOWN_BUILD_TESTS "Build MergeTown domain tests" ON)
if(MERGE_TOWN_BUILD_TESTS)
    enable_testing()
    add_subdirectory(tests/domain)
    add_subdirectory(tests/protocol)
endif()
