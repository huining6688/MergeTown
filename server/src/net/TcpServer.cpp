#include "TcpServer.h"

#include <utility>

#include <boost/asio/error.hpp>
#include <boost/system/error_code.hpp>

TcpServer::TcpServer(boost::asio::io_context &io,
    std::uint16_t port,
    ConnectionHandler onConnection):
    io_(io),
    acceptor_(io),
    onConnection_(std::move(onConnection))
{
    const boost::asio::ip::tcp::endpoint endpoint(boost::asio::ip::tcp::v4(),port);
    acceptor_.open(endpoint.protocol());
    acceptor_.set_option(boost::asio::ip::tcp::acceptor::reuse_address(true));
    acceptor_.bind(endpoint);
    acceptor_.listen();
}

void TcpServer::Start()
{
    if(!acceptor_.is_open())return;
    DoAccept();
}

void TcpServer::Stop()
{
    boost::system::error_code ignored;
    acceptor_.cancel(ignored);
    ignored.clear();
    acceptor_.close(ignored);
}

std::uint16_t TcpServer::Port() const
{
    return acceptor_.local_endpoint().port();
}

void TcpServer::DoAccept()
{
    acceptor_.async_accept(
        [this](const::boost::system::error_code&error,boost::asio::ip::tcp::socket socket)
        {
            if(error)return;
            
            const std::uint64_t connectionId=nextConnectionId_++;
            auto connection=std::make_shared<TcpConnection>
            (std::move(socket),connectionId);

            if(onConnection_)onConnection_(connection);
            connection->Start();
            DoAccept();
        }
    );
}