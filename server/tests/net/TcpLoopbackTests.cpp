#include <gtest/gtest.h>

#include <atomic>
#include <chrono>
#include <cstdint>
#include <future>
#include <memory>
#include <string>
#include <thread>
#include <vector>

#include <boost/asio/buffer.hpp>
#include <boost/asio/io_context.hpp>
#include <boost/asio/ip/address_v4.hpp>
#include <boost/asio/ip/tcp.hpp>
#include <boost/asio/read.hpp>
#include <boost/asio/write.hpp>

#include "FrameCodec.h"
#include "TcpConnection.h"
#include "TcpServer.h"

namespace
{
std::uint32_t DecodeLength(const std::string& header)
{
    return (static_cast<std::uint32_t>(static_cast<unsigned char>(header[0])) << 24) |
           (static_cast<std::uint32_t>(static_cast<unsigned char>(header[1])) << 16) |
           (static_cast<std::uint32_t>(static_cast<unsigned char>(header[2])) << 8) |
           static_cast<std::uint32_t>(static_cast<unsigned char>(header[3]));
}

std::string ReadFrame(boost::asio::ip::tcp::socket& socket)
{
    std::string header(4, '\0');
    boost::asio::read(socket, boost::asio::buffer(header));
    const std::uint32_t length = DecodeLength(header);
    std::string payload(length, '\0');
    if (length > 0)
    {
        boost::asio::read(socket, boost::asio::buffer(payload));
    }
    return payload;
}

class LoopbackCleanup
{
public:
    LoopbackCleanup(TcpServer& server,
                    boost::asio::io_context& io,
                    std::thread& ioThread)
        : server_(server), io_(io), ioThread_(ioThread)
    {
    }

    ~LoopbackCleanup()
    {
        server_.Stop();
        io_.stop();
        if (ioThread_.joinable())
        {
            ioThread_.join();
        }
    }

private:
    TcpServer& server_;
    boost::asio::io_context& io_;
    std::thread& ioThread_;
};

void InstallEchoHandler(const std::shared_ptr<TcpConnection>& connection)
{
    connection->SetFrameHandler(
        [](std::shared_ptr<TcpConnection> connection, std::string payload)
        {
            connection->SendFrame(payload);
        });
}
}

TEST(TcpLoopbackTests, EchoSingleFrame)
{
    boost::asio::io_context io;
    TcpServer server(io, 0, InstallEchoHandler);
    server.Start();

    const std::uint16_t port = server.Port();
    ASSERT_NE(port, 0);

    std::thread ioThread([&io]() { io.run(); });
    LoopbackCleanup cleanup(server, io, ioThread);

    boost::asio::io_context clientIo;
    boost::asio::ip::tcp::socket client(clientIo);
    client.connect(boost::asio::ip::tcp::endpoint(
        boost::asio::ip::address_v4::loopback(), port));

    const std::string payload = "hello frame";
    const std::string frame = FrameCodec::Encode(payload);
    boost::asio::write(client, boost::asio::buffer(frame));

    EXPECT_EQ(ReadFrame(client), payload);
}

TEST(TcpLoopbackTests, EchoMultipleFramesInOrder)
{
    boost::asio::io_context io;
    TcpServer server(io, 0, InstallEchoHandler);
    server.Start();

    const std::uint16_t port = server.Port();
    ASSERT_NE(port, 0);

    std::thread ioThread([&io]() { io.run(); });
    LoopbackCleanup cleanup(server, io, ioThread);

    boost::asio::io_context clientIo;
    boost::asio::ip::tcp::socket client(clientIo);
    client.connect(boost::asio::ip::tcp::endpoint(
        boost::asio::ip::address_v4::loopback(), port));

    const std::vector<std::string> payloads = {"one", "two", "three"};
    std::string chunk;
    for (const std::string& payload : payloads)
    {
        chunk += FrameCodec::Encode(payload);
    }
    boost::asio::write(client, boost::asio::buffer(chunk));

    for (const std::string& payload : payloads)
    {
        EXPECT_EQ(ReadFrame(client), payload);
    }
}

TEST(TcpLoopbackTests, CloseHandlerInvokedOnce)
{
    boost::asio::io_context io;
    std::promise<std::uint64_t> closedConnection;
    std::future<std::uint64_t> closedFuture = closedConnection.get_future();
    std::atomic<int> closeCount{0};

    TcpServer server(
        io,
        0,
        [&closedConnection, &closeCount](std::shared_ptr<TcpConnection> connection)
        {
            connection->SetFrameHandler(
                [](std::shared_ptr<TcpConnection> connection, std::string payload)
                {
                    connection->SendFrame(payload);
                });
            connection->SetCloseHandler(
                [&closedConnection, &closeCount](std::uint64_t id)
                {
                    closeCount.fetch_add(1);
                    try
                    {
                        closedConnection.set_value(id);
                    }
                    catch (...)
                    {
                    }
                });
        });
    server.Start();

    const std::uint16_t port = server.Port();
    ASSERT_NE(port, 0);

    std::thread ioThread([&io]() { io.run(); });
    LoopbackCleanup cleanup(server, io, ioThread);

    boost::asio::io_context clientIo;
    boost::asio::ip::tcp::socket client(clientIo);
    client.connect(boost::asio::ip::tcp::endpoint(
        boost::asio::ip::address_v4::loopback(), port));

    const std::string payload = "closing";
    const std::string frame = FrameCodec::Encode(payload);
    boost::asio::write(client, boost::asio::buffer(frame));
    ASSERT_EQ(ReadFrame(client), payload);

    client.close();

    ASSERT_EQ(closedFuture.wait_for(std::chrono::seconds(5)),
              std::future_status::ready);
    EXPECT_EQ(closedFuture.get(), 1u);
    std::this_thread::sleep_for(std::chrono::milliseconds(50));
    EXPECT_EQ(closeCount.load(), 1);
}
