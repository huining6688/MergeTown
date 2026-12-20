add_library(merge_town_domain STATIC
    BoardModel.cpp
    BoardSnapshot.cpp
    MergeRule.cpp
    GeneratorModel.cpp
    DeterministicRandom.cpp
    SystemClock.cpp
    BoardStateMachine.cpp
    BoardService.cpp
    Replay.cpp
)

target_include_directories(merge_town_domain PUBLIC ${CMAKE_CURRENT_SOURCE_DIR})
target_compile_features(merge_town_domain PUBLIC cxx_std_17)
target_compile_options(merge_town_domain PRIVATE -Wall -Wextra)
