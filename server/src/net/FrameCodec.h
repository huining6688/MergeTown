#pragma once

#include<cstddef>
#include<cstdint>
#include<string>
#include<vector>

class FrameCodec
{
public:
    static constexpr std::uint32_t kMaxPayloadBytes =1024U*1024U;

    static std::string Encode(const std::string& payload);

    bool Feed(const char *data,std:: size_t size,std::vector<std::string>& outFramese);
    void Clear();

    std:: size_t BufferBytes() const;

private:
    std:: string buffer_;
};