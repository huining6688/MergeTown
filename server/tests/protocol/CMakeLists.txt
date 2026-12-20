find_package(GTest REQUIRED)

add_executable(merge_town_protocol_tests
    ProtocolSmokeTests.cpp
)

target_link_libraries(merge_town_protocol_tests PRIVATE
    merge_town_protocol
    GTest::gtest_main
)

target_compile_options(merge_town_protocol_tests PRIVATE -Wall -Wextra)

include(GoogleTest)
gtest_discover_tests(merge_town_protocol_tests)
