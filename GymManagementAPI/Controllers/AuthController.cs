using GymManagementAPI.Infrastructure;
using GymManagementBLL.BusinessServices.Interfaces;
using GymManagementBLL.DTOs.Auth;
using GymManagementBLL.Errors;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace GymManagementAPI.Controllers
{
    /// <summary>
    /// Register, login, refresh, logout. The access token (15 min) is returned in the JSON body;
    /// the refresh token (7 days) is stored in an httpOnly cookie that JavaScript can't read.
    /// </summary>
    [Route("api/auth")]
    [RequireTrustedOrigin] // the refresh cookie must not be usable from another website (CSRF)
    public sealed class AuthController(IAuthService authService) : ApiControllerBase
    {
        private const string RefreshCookieName = "gym_refresh";

        /// <summary>Member self sign-up. Creates the account + member profile and logs in.</summary>
        [HttpPost("register")]
        [AllowAnonymous]
        [EnableRateLimiting(AppPolicies.AuthRateLimit)]
        [ProducesResponseType<AuthResponse>(StatusCodes.Status201Created)]
        [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
        public async Task<ActionResult<AuthResponse>> Register(RegisterRequest request, CancellationToken ct)
        {
            var result = await authService.RegisterAsync(request, ct);
            if (result.IsFailure)
                return Problem(result.Error);

            SetRefreshCookie(result.Value);
            return Created("/api/auth/me", result.Value.Response);
        }

        /// <summary>Logs in with email + password. 5 wrong attempts lock the account for 15 minutes.</summary>
        [HttpPost("login")]
        [AllowAnonymous]
        [EnableRateLimiting(AppPolicies.AuthRateLimit)]
        [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
        public async Task<ActionResult<AuthResponse>> Login(LoginRequest request, CancellationToken ct)
        {
            var result = await authService.LoginAsync(request, ct);
            if (result.IsFailure)
                return Problem(result.Error);

            SetRefreshCookie(result.Value);
            return Ok(result.Value.Response);
        }

        /// <summary>Gets a new access token using the refresh cookie. The cookie is replaced (rotation).</summary>
        [HttpPost("refresh")]
        [AllowAnonymous]
        [EnableRateLimiting(AppPolicies.RefreshRateLimit)]
        [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
        public async Task<ActionResult<AuthResponse>> Refresh(CancellationToken ct)
        {
            // X-Session-User: the user id this tab is signed in as. If the cookie now belongs to another account
            // (signed in in another tab), the cookie is left alone and 409 Auth.SessionChanged tells the tab to reload.
            int? expectedUserId = int.TryParse(Request.Headers["X-Session-User"].ToString(), out var id) ? id : null;

            var result = await authService.RefreshAsync(Request.Cookies[RefreshCookieName], ct, expectedUserId);
            if (result.IsFailure)
            {
                if (result.Error != AuthErrors.SessionChanged)
                    DeleteRefreshCookie();
                return Problem(result.Error);
            }

            SetRefreshCookie(result.Value);
            return Ok(result.Value.Response);
        }

        /// <summary>Logs out: revokes the refresh token and deletes the cookie. Works even if the access token expired.</summary>
        [HttpPost("logout")]
        [AllowAnonymous]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        public async Task<IActionResult> Logout(CancellationToken ct)
        {
            await authService.LogoutAsync(Request.Cookies[RefreshCookieName], ct);
            DeleteRefreshCookie();
            return NoContent();
        }

        /// <summary>The logged-in user (roles, memberId/trainerId, mustChangePassword).</summary>
        [HttpGet("me")]
        [ProducesResponseType<CurrentUserResponse>(StatusCodes.Status200OK)]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
        public async Task<ActionResult<CurrentUserResponse>> Me(CancellationToken ct)
        {
            var result = await authService.GetCurrentUserAsync(CurrentUserId, ct);
            return result.IsSuccess ? Ok(result.Value) : Problem(result.Error);
        }

        /// <summary>Changes the password. Other sessions are signed out; this one gets new tokens.</summary>
        [HttpPost("change-password")]
        [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
        [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
        public async Task<ActionResult<AuthResponse>> ChangePassword(ChangePasswordRequest request, CancellationToken ct)
        {
            var result = await authService.ChangePasswordAsync(CurrentUserId, request, ct);
            if (result.IsFailure)
                return Problem(result.Error);

            SetRefreshCookie(result.Value);
            return Ok(result.Value.Response);
        }

        /// <summary>
        /// Emails a reset link. Always returns the same 200 message, even for an unknown email,
        /// so this endpoint can't be used to discover who has an account.
        /// </summary>
        [HttpPost("forgot-password")]
        [AllowAnonymous]
        [EnableRateLimiting(AppPolicies.AuthRateLimit)]
        [ProducesResponseType<MessageResponse>(StatusCodes.Status200OK)]
        [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
        public async Task<ActionResult<MessageResponse>> ForgotPassword(ForgotPasswordRequest request, CancellationToken ct)
        {
            await authService.ForgotPasswordAsync(request, ct);
            return Ok(new MessageResponse("If an account with this email exists, we've sent it a link to reset the password."));
        }

        /// <summary>Sets a new password using the email + token from the reset link. All sessions are signed out.</summary>
        [HttpPost("reset-password")]
        [AllowAnonymous]
        [EnableRateLimiting(AppPolicies.AuthRateLimit)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
        public async Task<IActionResult> ResetPassword(ResetPasswordRequest request, CancellationToken ct)
        {
            var result = await authService.ResetPasswordAsync(request, ct);
            return result.IsSuccess ? NoContent() : Problem(result.Error);
        }

        /// <summary>The invited admin / trainer / member chooses their first password (the link works once). Then they log in.</summary>
        [HttpPost("accept-invite")]
        [AllowAnonymous]
        [EnableRateLimiting(AppPolicies.AuthRateLimit)]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
        [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
        public async Task<IActionResult> AcceptInvite(AcceptInviteRequest request, CancellationToken ct)
        {
            var result = await authService.AcceptInviteAsync(request, ct);
            return result.IsSuccess ? NoContent() : Problem(result.Error);
        }

        #region Cookie Helpers

        // HttpOnly: JavaScript can't read it (safe from XSS).
        // Secure: only sent over HTTPS.
        // SameSite=Lax: not sent with cross-site POSTs (protects against CSRF).
        // Path=/api/auth: only sent to the auth endpoints, not with every request.
        private static CookieOptions RefreshCookieOptions(DateTime? expiresAt = null) => new()
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.Lax,
            Path = "/api/auth",
            Expires = expiresAt,
        };

        private void SetRefreshCookie(AuthResult result)
            => Response.Cookies.Append(RefreshCookieName, result.RefreshToken, RefreshCookieOptions(result.RefreshTokenExpiresAt));

        private void DeleteRefreshCookie()
            => Response.Cookies.Delete(RefreshCookieName, RefreshCookieOptions());

        #endregion
    }
}
