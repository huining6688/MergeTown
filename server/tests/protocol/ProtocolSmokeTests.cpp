#include <gtest/gtest.h>

#include <string>

#include "merge_town.pb.h"

TEST(ProtocolSmoke, EnvelopeWithCommandRequestRoundTrips)
{
    mergetown::Envelope envelope;
    envelope.set_protocol_version(1);
    envelope.set_seq(42);
    envelope.set_request_id("smoke-1");

    auto* command = envelope.mutable_command_request();
    command->set_request_id("smoke-1");
    command->set_expected_version(7);
    command->set_kind(mergetown::COMMAND_KIND_MERGE);
    command->set_from_x(0);
    command->set_from_y(4);
    command->set_to_x(1);
    command->set_to_y(4);

    std::string bytes;
    ASSERT_TRUE(envelope.SerializeToString(&bytes));

    mergetown::Envelope parsed;
    ASSERT_TRUE(parsed.ParseFromString(bytes));

    EXPECT_EQ(parsed.protocol_version(), 1);
    EXPECT_EQ(parsed.seq(), 42u);
    EXPECT_EQ(parsed.body_case(), mergetown::Envelope::kCommandRequest);
    EXPECT_TRUE(parsed.has_command_request());
    EXPECT_EQ(parsed.command_request().request_id(), "smoke-1");
    EXPECT_EQ(parsed.command_request().expected_version(), 7);
    EXPECT_EQ(parsed.command_request().kind(), mergetown::COMMAND_KIND_MERGE);
    EXPECT_EQ(parsed.command_request().to_x(), 1);
}
