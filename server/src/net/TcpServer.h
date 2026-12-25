#pragma once

#include <cstdint>
#include <functional>
#include <memory>

#include <boost/asio/io_context.hpp>
#include <boost/asio/ip/tcp.hpp>

#include "TcpConnection.h"

class TcpServer
{
public:
    using ConnectionHandler = std::function<void(std::shared_ptr<TcpConnection>)>;

    TcpServer(boost::asio::io_context& io,
              std::uint16_t port,
              ConnectionHandler onConnection);

    TcpServer(const TcpServer&) = delete;
    TcpServer& operator=(const TcpServer&) = delete;

    void Start();
    void Stop();
    std::uint16_t Port() const;

private:
    void DoAccept();

    boost::asio::io_context& io_;
    boost::asio::ip::tcp::acceptor acceptor_;
    ConnectionHandler onConnection_;
    std::uint64_t nextConnectionId_ = 1;
};
