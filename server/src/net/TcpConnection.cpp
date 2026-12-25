#include "TcpConnection.h"

#include <utility>
#include <vector>

#include <boost/asio/buffer.hpp>
#include <boost/asio/dispatch.hpp>
#include <boost/asio/post.hpp>
#include <boost/asio/write.hpp>
#include <boost/system/error_code.hpp>

TcpConnection::TcpConnection(boost::asio::ip::tcp::socket socket,std::uint64_t id):socket_(std::move(socket)),id_(id),readBuffer_(8192,'\0'){}

void TcpConnection::SetFrameHandler(FrameHandler handler)
{
    frameHandler_=std::move(handler);
}

void TcpConnection::SetCloseHandler(CloseHandler handler)
{
    closeHandler_=std::move(handler);
}

std::uint64_t TcpConnection::Id()const
{
    return id_;
}

boost::asio::ip::tcp::socket& TcpConnection:: Socket()
{
    return socket_;
}

void TcpConnection::SendFrame(const std::string& payload)
{
    std::string frame=FrameCodec::Encode(payload);
    auto self=shared_from_this();

    boost::asio::post(socket_.get_executor(),
    [self,frame=std::move(frame)]()mutable
    {
        if(self->closed_)return;
        self->writeQueue_.push_back(std::move(frame));
        if(!self->writing_)
        {
            self->DoWrite();
        }
    }
    );
}

void TcpConnection::HandleClosed()
{
    if(closed_)return;

    closed_=true;
    writing_=false;
    writeQueue_.clear();
    frameHandler_=nullptr;

    boost::system::error_code ignored;
    socket_.shutdown(boost::asio::ip::tcp::socket::shutdown_both,ignored);
    socket_.close(ignored);

    if(closeHandler_)
    {
        CloseHandler handler=std::move(closeHandler_);
        closeHandler_=nullptr;
        handler(id_);
    }
}

void TcpConnection::Close()
{
    auto self=shared_from_this();

    boost::asio::dispatch(socket_.get_executor(),
        [self]()
        {
            self->HandleClosed();
        }
    );
}

void TcpConnection::DoRead()
{
    if(closed_)return;

    auto self=shared_from_this();
    socket_.async_read_some(boost::asio::buffer(readBuffer_),
    [self](const boost::system::error_code& error,std::size_t bytesRead)
    {
        if(error)
        {
            self->HandleClosed();
            return;
        }

        std::vector<std::string> frames;
        if(!self->codec_.Feed(self->readBuffer_.data(),bytesRead,frames))
        {
            self->HandleClosed();
            return;
        }

        for(std::string& frame:frames)
        {
            if(self->closed_)break;
            if(!self->frameHandler_)
            {
                continue;
            }

            FrameHandler handler=self->frameHandler_;
            handler(self,std::move(frame));
        }

        if(!self->closed_)self->DoRead();
    }
    );
}

void TcpConnection::DoWrite()
{
    if(closed_||writeQueue_.empty())
    {
        writing_=false;
        return;
    }

    writing_=true;
    auto self=shared_from_this();
    boost::asio::async_write(
        socket_,
        boost::asio::buffer(writeQueue_.front()),
        [self](const boost::system::error_code&error,std::size_t)
        {
            if(error) 
            {
                self->HandleClosed();
                return;
            }

            if(self->closed_)return;
            if(self->writeQueue_.empty())
            {
                self->writing_=false;
                return;
            }

            self->writeQueue_.pop_front();
            self->DoWrite();
        }
    );
}
