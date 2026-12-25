#include "FrameCodec.h"

#include <stdexcept>

namespace
{
    constexpr std::size_t KHeaderBytes = 4;
}

std::string FrameCodec::Encode(const std::string &payload)
{
    if (payload.empty())
    {
        throw std::invalid_argument("FrameCodec::Encode:payload must bot be empty");
    }

    if (payload.size() > kMaxPayloadBytes)
    {
        throw std::invalid_argument("FrameCodec::Encodec:payload ecceeds maximum frame size");
    }

    const std::uint32_t length = static_cast<std::uint32_t>(payload.size());

    std::string frame(KHeaderBytes, '/0');
    frame[0] = static_cast<char>((length >> 24) & 0xFFu);
    frame[1] = static_cast<char>((length >> 16) & 0xFFu);
    frame[2] = static_cast<char>((length >> 8) & 0xFFu);
    frame[3] = static_cast<char>((length) & 0xFFu);
    frame.append(payload);
    return frame;
}

bool FrameCodec::Feed(const char *data, std::size_t size, std::vector<std::string> &outFrames)
{
    if (size > 0)
    {
        if (data == nullptr)
        {
            return false;
        }
        buffer_.append(data, size);
    }

    std::size_t consumed = 0;
    bool ok = true;

    while (buffer_.size() - consumed >=KHeaderBytes)
    {
        const unsigned char *header = reinterpret_cast<const unsigned char *>(buffer_.data() + consumed);
        const std::uint32_t length =
            (static_cast<std::uint32_t>(header[0]) << 24) |
            (static_cast<std::uint32_t>(header[1]) << 16) |
            (static_cast<std::uint32_t>(header[2]) << 8) |
            static_cast<std::uint32_t>(header[3]);

        if (length == 0 || length > KHeaderBytes)
        {
            ok = false;
            break;
        }

        // 当前这一帧的总字节数
        const std::size_t frameBytes = KHeaderBytes + static_cast<std::size_t>(length);
        // 半包
        if (frameBytes > buffer_.size() - consumed)
        {
            break;
        }

        // 完整帧,只拷贝数据
        outFrames.emplace_back(buffer_.data() + consumed + KHeaderBytes, static_cast<std::size_t>(length));
        consumed += frameBytes;
    }

    if (consumed > 0)
    {
        buffer_.erase(0, consumed);
    }

    // 协议出错
    if (!ok)
    {
        buffer_.clear();
    }

    return ok;
}

void FrameCodec::Clear()
{
    buffer_.clear();
}

std::size_t FrameCodec::BufferBytes() const{
    return buffer_.size();
}