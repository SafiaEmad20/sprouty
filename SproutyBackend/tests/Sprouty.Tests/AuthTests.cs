using Sprouty.Application.DTOs.Auth;
using Sprouty.Application.Exceptions;
using Sprouty.Tests.Fakes;

namespace Sprouty.Tests
{
    public class AuthTests
    {
        [Fact]
        public async Task Register_trims_and_lowercases_the_email_and_always_gives_role_User()
        {
            var store = new TestStore();

            var response = await store.AuthService().RegisterAsync(new RegisterRequest
            {
                Name = "Sohila",
                Email = "  Sohila@Example.COM ",
                Password = "Password123"
            });

            Assert.Equal("sohila@example.com", response.Email);
            Assert.Equal("User", response.Role);
            Assert.False(string.IsNullOrEmpty(response.Token));
            Assert.Equal("sohila@example.com", Assert.Single(store.Users).Email);
        }

        [Fact]
        public async Task Register_with_an_existing_email_is_a_conflict()
        {
            var store = new TestStore();
            store.AddUser("taken@test.com");

            await Assert.ThrowsAsync<ConflictException>(() => store.AuthService().RegisterAsync(new RegisterRequest
            {
                Name = "Someone",
                Email = "TAKEN@test.com",
                Password = "Password123"
            }));
        }

        [Fact]
        public async Task Register_never_stores_the_plain_password()
        {
            var store = new TestStore();

            await store.AuthService().RegisterAsync(new RegisterRequest { Name = "Ali", Email = "ali@test.com", Password = "Password123" });

            Assert.NotEqual("Password123", store.Users.Single().PasswordHash);
        }

        [Fact]
        public async Task Login_works_with_the_right_password()
        {
            var store = new TestStore();
            store.AddUser("owner@test.com");

            var response = await store.AuthService().LoginAsync(new LoginRequest { Email = "Owner@test.com", Password = "Password123" });

            Assert.Equal("owner@test.com", response.Email);
        }

        [Fact]
        public async Task Wrong_password_and_unknown_email_give_the_same_error()
        {
            var store = new TestStore();
            store.AddUser("owner@test.com");

            var wrongPassword = await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                store.AuthService().LoginAsync(new LoginRequest { Email = "owner@test.com", Password = "WrongPass1" }));
            var unknownEmail = await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                store.AuthService().LoginAsync(new LoginRequest { Email = "nobody@test.com", Password = "Password123" }));

            Assert.Equal(wrongPassword.Message, unknownEmail.Message);
        }

        [Fact]
        public async Task Forgot_password_for_an_unknown_email_sends_nothing_and_does_not_fail()
        {
            var store = new TestStore();

            await store.AuthService().ForgotPasswordAsync(new ForgotPasswordRequest { Email = "nobody@test.com" });

            Assert.Empty(store.Email.Sent);
            Assert.Empty(store.ResetTokens);
        }

        [Fact]
        public async Task Forgot_password_emails_a_link_and_stores_only_the_hash_for_15_minutes()
        {
            var store = new TestStore();
            store.AddUser("owner@test.com");

            await store.AuthService().ForgotPasswordAsync(new ForgotPasswordRequest { Email = "owner@test.com" });

            var rawToken = store.Email.LastToken();
            var saved = Assert.Single(store.ResetTokens);
            Assert.NotEqual(rawToken, saved.TokenHash);
            Assert.Contains("/reset-password?token=", store.Email.Sent.Single().Link);
            Assert.True(saved.ExpiresAt <= DateTime.UtcNow.AddMinutes(15.1));
            Assert.True(saved.ExpiresAt >= DateTime.UtcNow.AddMinutes(14.9));
        }

        [Fact]
        public async Task Reset_password_works_once_and_the_token_cannot_be_reused()
        {
            var store = new TestStore();
            var user = store.AddUser("owner@test.com");
            var auth = store.AuthService();
            await auth.ForgotPasswordAsync(new ForgotPasswordRequest { Email = "owner@test.com" });
            var token = store.Email.LastToken();

            var request = new ResetPasswordRequest
            {
                Email = "owner@test.com",
                Token = token,
                NewPassword = "NewPassword1",
                ConfirmPassword = "NewPassword1"
            };

            await auth.ResetPasswordAsync(request);
            Assert.Equal(FakePasswordHasher.Hash("NewPassword1"), user.PasswordHash);

            await Assert.ThrowsAsync<ValidationException>(() => auth.ResetPasswordAsync(request));
        }

        [Fact]
        public async Task A_new_forgot_password_request_cancels_the_old_link()
        {
            var store = new TestStore();
            store.AddUser("owner@test.com");
            var auth = store.AuthService();

            await auth.ForgotPasswordAsync(new ForgotPasswordRequest { Email = "owner@test.com" });
            var oldToken = store.Email.LastToken();
            await auth.ForgotPasswordAsync(new ForgotPasswordRequest { Email = "owner@test.com" });
            var newToken = store.Email.LastToken();

            await Assert.ThrowsAsync<ValidationException>(() => auth.ResetPasswordAsync(new ResetPasswordRequest
            {
                Email = "owner@test.com", Token = oldToken, NewPassword = "NewPassword1", ConfirmPassword = "NewPassword1"
            }));

            await auth.ResetPasswordAsync(new ResetPasswordRequest
            {
                Email = "owner@test.com", Token = newToken, NewPassword = "NewPassword1", ConfirmPassword = "NewPassword1"
            });
        }

        [Fact]
        public async Task An_expired_or_unknown_token_is_rejected()
        {
            var store = new TestStore();
            store.AddUser("owner@test.com");
            var auth = store.AuthService();
            await auth.ForgotPasswordAsync(new ForgotPasswordRequest { Email = "owner@test.com" });
            var token = store.Email.LastToken();
            store.ResetTokens.Single().ExpiresAt = DateTime.UtcNow.AddMinutes(-1);

            await Assert.ThrowsAsync<ValidationException>(() => auth.ResetPasswordAsync(new ResetPasswordRequest
            {
                Email = "owner@test.com", Token = token, NewPassword = "NewPassword1", ConfirmPassword = "NewPassword1"
            }));
            await Assert.ThrowsAsync<ValidationException>(() => auth.ResetPasswordAsync(new ResetPasswordRequest
            {
                Email = "owner@test.com", Token = "not-a-real-token", NewPassword = "NewPassword1", ConfirmPassword = "NewPassword1"
            }));
        }

        [Fact]
        public async Task An_smtp_failure_is_hidden_from_the_caller()
        {
            var store = new TestStore();
            store.AddUser("owner@test.com");
            store.Email.Fail = true;

            // Same success answer as for any email, so nobody can learn which emails exist.
            await store.AuthService().ForgotPasswordAsync(new ForgotPasswordRequest { Email = "owner@test.com" });

            Assert.Single(store.ResetTokens);
        }
    }
}
