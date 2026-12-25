#include <gtest/gtest.h>

#include <cstddef>
#include <cstdint>
#include <stdexcept>
#include <string>
#include <vector>

#include "FrameCodec.h"

namespace
{
std::string MakeHeader(std::uint32_t length)
{
    std::string header(4, '\0');
    header[0] = static_cast<char>((length >> 24) & 0xFFu);
    header[1] = static_cast<char>((length >> 16) & 0xFFu);
    header[2] = static_cast<char>((length >> 8) & 0xFFu);
    header[3] = static_cast<char>(length & 0xFFu);
    return header;
}
}

TEST(FrameCodecTests, Encode_UsesBigEndianHeader)
{
    const std::string payload(258, 'x');
    const std::string frame = FrameCodec::Encode(payload);

    ASSERT_EQ(frame.size(), 4u + payload.size());
    EXPECT_EQ(static_cast<unsigned char>(frame[0]), 0u);
    EXPECT_EQ(static_cast<unsigned char>(frame[1]), 0u);
    EXPECT_EQ(static_cast<unsigned char>(frame[2]), 1u);
    EXPECT_EQ(static_cast<unsigned char>(frame[3]), 2u);
    EXPECT_EQ(frame.substr(4), payload);
}

TEST(FrameCodecTests, Feed_CompleteFrame)
{
    FrameCodec codec;
    std::vector<std::string> frames;
    const std::string frame = FrameCodec::Encode("hello");

    ASSERT_TRUE(codec.Feed(frame.data(), frame.size(), frames));
    ASSERT_EQ(frames.size(), 1u);
    EXPECT_EQ(frames[0], "hello");
    EXPECT_EQ(codec.BufferBytes(), 0u);
}

TEST(FrameCodecTests, Feed_SplitHeaderAcrossCalls)
{
    FrameCodec codec;
    std::vector<std::string> frames;
    const std::string frame = FrameCodec::Encode("split-header");

    ASSERT_TRUE(codec.Feed(frame.data(), 2, frames));
    EXPECT_TRUE(frames.empty());
    EXPECT_EQ(codec.BufferBytes(), 2u);

    ASSERT_TRUE(codec.Feed(frame.data() + 2, frame.size() - 2, frames));
    ASSERT_EQ(frames.size(), 1u);
    EXPECT_EQ(frames[0], "split-header");
    EXPECT_EQ(codec.BufferBytes(), 0u);
}

TEST(FrameCodecTests, Feed_TwoFramesInOneChunk)
{
    FrameCodec codec;
    std::vector<std::string> frames;
    const std::string chunk =
        FrameCodec::Encode("first") + FrameCodec::Encode("second");

    ASSERT_TRUE(codec.Feed(chunk.data(), chunk.size(), frames));
    ASSERT_EQ(frames.size(), 2u);
    EXPECT_EQ(frames[0], "first");
    EXPECT_EQ(frames[1], "second");
    EXPECT_EQ(codec.BufferBytes(), 0u);
}

TEST(FrameCodecTests, Feed_ByteByByte)
{
    FrameCodec codec;
    std::vector<std::string> frames;
    const std::string frame = FrameCodec::Encode("byte-by-byte");

    for (std::size_t index = 0; index < frame.size(); ++index)
    {
        ASSERT_TRUE(codec.Feed(frame.data() + index, 1, frames));
        if (index + 1 < frame.size())
        {
            EXPECT_TRUE(frames.empty());
        }
    }

    ASSERT_EQ(frames.size(), 1u);
    EXPECT_EQ(frames[0], "byte-by-byte");
    EXPECT_EQ(codec.BufferBytes(), 0u);
}

TEST(FrameCodecTests, Feed_PartialFrameNeedsMoreData)
{
    FrameCodec codec;
    std::vector<std::string> frames;
    const std::string payload = "partial-payload";
    const std::string frame = FrameCodec::Encode(payload);
    const std::size_t firstPart = 4 + 5;

    ASSERT_TRUE(codec.Feed(frame.data(), firstPart, frames));
    EXPECT_TRUE(frames.empty());
    EXPECT_EQ(codec.BufferBytes(), firstPart);

    ASSERT_TRUE(codec.Feed(frame.data() + firstPart, frame.size() - firstPart, frames));
    ASSERT_EQ(frames.size(), 1u);
    EXPECT_EQ(frames[0], payload);
    EXPECT_EQ(codec.BufferBytes(), 0u);
}

TEST(FrameCodecTests, Feed_ZeroLengthHeaderRejected)
{
    FrameCodec codec;
    std::vector<std::string> frames;
    const std::string header = MakeHeader(0);

    EXPECT_FALSE(codec.Feed(header.data(), header.size(), frames));
    EXPECT_TRUE(frames.empty());
}

TEST(FrameCodecTests, Feed_TooLargeHeaderRejected)
{
    FrameCodec codec;
    std::vector<std::string> frames;
    const std::string header = MakeHeader(FrameCodec::kMaxPayloadBytes + 1);

    EXPECT_FALSE(codec.Feed(header.data(), header.size(), frames));
    EXPECT_TRUE(frames.empty());
}

TEST(FrameCodecTests, Feed_MaxLengthHeaderWaitsForPayload)
{
    FrameCodec codec;
    std::vector<std::string> frames;
    const std::string header = MakeHeader(FrameCodec::kMaxPayloadBytes);

    ASSERT_TRUE(codec.Feed(header.data(), header.size(), frames));
    EXPECT_TRUE(frames.empty());
    EXPECT_EQ(codec.BufferBytes(), 4u);
}

TEST(FrameCodecTests, Encode_RejectsEmptyAndOversized)
{
    EXPECT_THROW(FrameCodec::Encode(std::string()), std::invalid_argument);
    EXPECT_THROW(FrameCodec::Encode(std::string(FrameCodec::kMaxPayloadBytes + 1, 'x')),
                 std::invalid_argument);

    const std::string payload(FrameCodec::kMaxPayloadBytes, 'x');
    const std::string frame = FrameCodec::Encode(payload);
    ASSERT_EQ(frame.size(), 4u + payload.size());
    EXPECT_EQ(static_cast<unsigned char>(frame[0]), 0u);
    EXPECT_EQ(static_cast<unsigned char>(frame[1]), 16u);
    EXPECT_EQ(static_cast<unsigned char>(frame[2]), 0u);
    EXPECT_EQ(static_cast<unsigned char>(frame[3]), 0u);
}

TEST(FrameCodecTests, Clear_DropsBufferedPartialData)
{
    FrameCodec codec;
    std::vector<std::string> frames;
    const std::string header = MakeHeader(10);

    ASSERT_TRUE(codec.Feed(header.data(), 2, frames));
    EXPECT_EQ(codec.BufferBytes(), 2u);
    codec.Clear();
    EXPECT_EQ(codec.BufferBytes(), 0u);

    const std::string frame = FrameCodec::Encode("fresh");
    ASSERT_TRUE(codec.Feed(frame.data(), frame.size(), frames));
    ASSERT_EQ(frames.size(), 1u);
    EXPECT_EQ(frames[0], "fresh");
}
