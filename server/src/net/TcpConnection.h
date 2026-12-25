#pragma once

#include <cstdint>
#include <deque>
#include <functional>
#include <memory>
#include <string>

#include <boost/asio/ip/tcp.hpp>

#include "FrameCodec.h"

class TcpConnection : public std::enable_shared_from_this<TcpConnection>
{
public:
    using FrameHandler =
        std::function<void(std::shared_ptr<TcpConnection>, std::string)>;
    using CloseHandler = std::function<void(std::uint64_t)>;

    TcpConnection(boost::asio::ip::tcp::socket socket, std::uint64_t id);

    TcpConnection(const TcpConnection&) = delete;
    TcpConnection& operator=(const TcpConnection&) = delete;

    void SetFrameHandler(FrameHandler handler);
    void SetCloseHandler(CloseHandler handler);

    void Start();
    void SendFrame(const std::string& payload);
    void Close();

    std::uint64_t Id() const;
    boost::asio::ip::tcp::socket& Socket();

private:
    void DoRead();
    void DoWrite();
    void HandleClosed();

    boost::asio::ip::tcp::socket socket_;
    std::uint64_t id_;
    FrameCodec codec_;
    std::string readBuffer_;
    std::deque<std::string> writeQueue_;
    bool writing_ = false;
    bool closed_ = false;
    bool started_ = false;
    FrameHandler frameHandler_;
    CloseHandler closeHandler_;
};
