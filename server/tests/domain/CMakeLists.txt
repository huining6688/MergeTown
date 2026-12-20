find_package(GTest REQUIRED)
find_package(Threads REQUIRED)

add_executable(merge_town_domain_tests
    CellModelTests.cpp
    BoardModelTests.cpp
    BoardSnapshotTests.cpp
    MergeRuleTests.cpp
    GeneratorModelTests.cpp
    DeterministicRandomTests.cpp
    BoardStateMachineTests.cpp
    BoardServiceTests.cpp
    BoardBusyTests.cpp
    BoardRefillTests.cpp
    BoardBoundaryTests.cpp
    BoardGeneratorTests.cpp
    ReplayTests.cpp
)

target_link_libraries(merge_town_domain_tests
    PRIVATE
        merge_town_domain
        GTest::gtest_main
        Threads::Threads
)

target_compile_options(merge_town_domain_tests PRIVATE -Wall -Wextra)

add_test(NAME merge_town_domain_tests COMMAND merge_town_domain_tests)
set_tests_properties(merge_town_domain_tests PROPERTIES TIMEOUT 120)
