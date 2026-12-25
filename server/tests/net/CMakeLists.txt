find_package(GTest REQUIRED)

add_executable(merge_town_net_tests
    FrameCodecTests.cpp
    TcpLoopbackTests.cpp
)

target_link_libraries(merge_town_net_tests PRIVATE
    merge_town_net
    GTest::gtest_main
)

target_compile_options(merge_town_net_tests PRIVATE -Wall -Wextra)

add_test(NAME merge_town_net_tests COMMAND merge_town_net_tests)
set_tests_properties(merge_town_net_tests PROPERTIES TIMEOUT 60)
