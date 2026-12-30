#include "venetium_w10m/browser/webapp_document_state.h"

#include "testing/gtest/include/gtest/gtest.h"
#include "url/gurl.h"

namespace venetium_w10m {
namespace {
url::Origin Https(const char* url) {
  return url::Origin::Create(GURL(url));
}

TEST(WebAppDocumentStateTest, SameOriginDocumentPromotesOnlyMatchingCommit) {
  WebAppDocumentState state;
  const auto origin = Https("https://mini.example/launch?secret=not-stored");
  ASSERT_TRUE(state.Authorize(1, origin));
  state.NavigationStarted(1, 44, true, false);
  auto pending = state.PrepareCommit(1, 44, origin, true, false);
  ASSERT_TRUE(pending);
  EXPECT_FALSE(state.Accepts(1, origin, pending->token, true));
  EXPECT_TRUE(state.Commit(1, 44, origin, true, true, false));
  EXPECT_TRUE(state.Accepts(1, origin, pending->token, true));
  EXPECT_TRUE(state.Accepts(1, origin, pending->token.ToString(), true));
  EXPECT_FALSE(state.Accepts(1, origin, std::string("stale-token"), true));
  EXPECT_FALSE(state.Accepts(1, origin, pending->token, false));
}

TEST(WebAppDocumentStateTest, RedirectDropsOldPendingTokenAndOrigin) {
  WebAppDocumentState state;
  const auto allowed = Https("https://mini.example/");
  const auto redirected = Https("https://other.example/");
  ASSERT_TRUE(state.Authorize(2, allowed));
  state.NavigationStarted(2, 90, true, false);
  auto before_redirect = state.PrepareCommit(2, 90, allowed, true, false);
  ASSERT_TRUE(before_redirect);
  state.Redirected(2, 90, true);
  EXPECT_EQ(nullptr, state.pending(2));
  EXPECT_FALSE(state.PrepareCommit(2, 90, redirected, true, false));
  EXPECT_FALSE(state.Commit(2, 90, redirected, true, true, false));
  EXPECT_FALSE(state.Accepts(2, allowed, before_redirect->token, true));
}

TEST(WebAppDocumentStateTest, NewNavigationRevokesPriorDocumentImmediately) {
  WebAppDocumentState state;
  const auto origin = Https("https://mini.example/");
  ASSERT_TRUE(state.Authorize(3, origin));
  state.NavigationStarted(3, 10, true, false);
  auto first = state.PrepareCommit(3, 10, origin, true, false);
  ASSERT_TRUE(first);
  ASSERT_TRUE(state.Commit(3, 10, origin, true, true, false));
  ASSERT_TRUE(state.Accepts(3, origin, first->token, true));
  state.NavigationStarted(3, 11, true, false);
  EXPECT_FALSE(state.Accepts(3, origin, first->token, true));
  EXPECT_FALSE(state.PrepareCommit(3, 10, origin, true, false));
}

TEST(WebAppDocumentStateTest, FailedOrStaleCommitCannotPromotePendingToken) {
  WebAppDocumentState state;
  const auto origin = Https("https://mini.example/");
  ASSERT_TRUE(state.Authorize(4, origin));
  state.NavigationStarted(4, 17, true, false);
  auto pending = state.PrepareCommit(4, 17, origin, true, false);
  ASSERT_TRUE(pending);
  EXPECT_FALSE(state.Commit(4, 16, origin, true, true, false));
  EXPECT_FALSE(state.Commit(4, 17, origin, true, false, false));
  EXPECT_FALSE(state.Accepts(4, origin, pending->token, true));
}

TEST(WebAppDocumentStateTest, SubframesAndNonHttpsOriginsCannotAuthorize) {
  WebAppDocumentState state;
  EXPECT_FALSE(state.Authorize(5, Https("http://mini.example/")));
  EXPECT_TRUE(state.Authorize(5, Https("https://mini.example/")));
  state.NavigationStarted(5, 23, false, false);
  EXPECT_FALSE(state.PrepareCommit(5, 23, Https("https://mini.example/"),
                                   false, false));
}

}  // namespace
}  // namespace venetium_w10m
