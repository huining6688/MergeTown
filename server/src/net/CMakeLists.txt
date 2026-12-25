find_package(Boost REQUIRED)
find_package(Threads REQUIRED)

add_library(merge_town_net STATIC
    FrameCodec.cpp
    TcpConnection.cpp
    TcpServer.cpp
)

target_include_directories(merge_town_net PUBLIC
    ${CMAKE_CURRENT_SOURCE_DIR}
)

target_compile_features(merge_town_net PUBLIC cxx_std_17)
target_compile_options(merge_town_net PRIVATE -Wall -Wextra)

target_link_libraries(merge_town_net PUBLIC
    Boost::boost
    Threads::Threads
)
