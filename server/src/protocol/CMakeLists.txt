find_package(Protobuf REQUIRED)

add_library(merge_town_protocol STATIC
    generated/merge_town.pb.cc
)

target_include_directories(merge_town_protocol PUBLIC
    ${CMAKE_CURRENT_SOURCE_DIR}/generated
)

target_link_libraries(merge_town_protocol PUBLIC
    protobuf::libprotobuf
)
