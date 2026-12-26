using Matrimony.Application.Auth;
using Matrimony.Application.Common;
using Matrimony.Domain.Members;
using Matrimony.Domain.Security;
using Matrimony.Infrastructure.Persistence;
using Matrimony.Infrastructure.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Matrimony.Infrastructure.Identity;

public sealed class AuthService(
    UserManager<AppUser> users,
    AppDbContext db,
    OtpService otp,
    TokenService tokens,
    TimeProvider time) : IAuthService
{
    // ---------- registration ----------

    public async Task<RegisterResponse> RegisterAsync(RegisterRequest request, CancellationToken ct)
    {
        var phone = PhoneNumbers.Normalize(request.Phone) ?? throw new AppException("invalid_phone", "Enter a valid mobile number.");
        var email = request.Email.Trim().ToLowerInvariant();
        var now = time.GetUtcNow();

        var byPhone = await users.FindByNameAsync(phone);
        var byEmail = await users.FindByEmailAsync(email);

        // Someone already finished sign-up with this phone or email.
        if (byPhone is { PhoneNumberConfirmed: true, EmailConfirmed: true } || byEmail is { PhoneNumberConfirmed: true, EmailConfirmed: true })
            throw new AppException("account_exists", "An account with this mobile number or email already exists. Try signing in.", 409);

        // Abandoned, unverified sign-ups are reused or cleaned up so they cannot block the real owner.
        var user = byPhone ?? byEmail;
        if (byPhone is not null && byEmail is not null && byPhone.Id != byEmail.Id)
            await users.DeleteAsync(byEmail);

        if (user is null)
        {
            user = new AppUser { Id = Guid.CreateVersion7(), UserName = phone, PhoneNumber = phone, Email = email, CreatedAt = now };
            Succeeded(await users.CreateAsync(user, request.Password));
            Succeeded(await users.AddToRoleAsync(user, Roles.Member));
            db.MemberProfiles.Add(new MemberProfile { UserId = user.Id, CreatedFor = request.CreatedFor, CreatedAt = now, UpdatedAt = now });
        }
        else
        {
            user.UserName = phone;
            user.PhoneNumber = phone;
            user.Email = email;
            Succeeded(await users.UpdateAsync(user));
            Succeeded(await users.RemovePasswordAsync(user));
            Succeeded(await users.AddPasswordAsync(user, request.Password));
            var profile = await db.MemberProfiles.FindAsync([user.Id], ct);
            if (profile is null) db.MemberProfiles.Add(new MemberProfile { UserId = user.Id, CreatedFor = request.CreatedFor, CreatedAt = now, UpdatedAt = now });
            else { profile.CreatedFor = request.CreatedFor; profile.UpdatedAt = now; }
        }
        await db.SaveChangesAsync(ct);

        await otp.SendAsync(user.Id, OtpPurpose.RegisterPhone, OtpChannel.Sms, phone, ct);
        await otp.SendAsync(user.Id, OtpPurpose.RegisterEmail, OtpChannel.Email, email, ct);
        return new RegisterResponse(user.Id, PhoneNumbers.Mask(phone), PhoneNumbers.MaskEmail(email));
    }

    public async Task<AuthSession> VerifyRegistrationAsync(VerifyRegistrationRequest request, CancellationToken ct)
    {
        var user = await users.FindByIdAsync(request.RegistrationId.ToString())
            ?? throw new AppException("otp_invalid", "That code is not correct or has expired.");

        await otp.VerifyAllAsync(user.Id,
        [
            new OtpCheck(OtpPurpose.RegisterPhone, OtpChannel.Sms, user.PhoneNumber!, request.PhoneCode),
            new OtpCheck(OtpPurpose.RegisterEmail, OtpChannel.Email, user.Email!, request.EmailCode),
        ], ct);

        user.PhoneNumberConfirmed = true;
        user.EmailConfirmed = true;
        Succeeded(await users.UpdateAsync(user));
        return await IssueSessionAsync(user, reactivated: false, ct);
    }

    public async Task ResendOtpAsync(ResendOtpRequest request, CancellationToken ct)
    {
        var user = await users.FindByIdAsync(request.RegistrationId.ToString());
        if (user is null || (user.PhoneNumberConfirmed && user.EmailConfirmed)) return; // nothing to resend, reveal nothing

        if (request.Channel == ResendChannel.Phone && !user.PhoneNumberConfirmed)
            await otp.SendAsync(user.Id, OtpPurpose.RegisterPhone, OtpChannel.Sms, user.PhoneNumber!, ct);
        else if (request.Channel == ResendChannel.Email && !user.EmailConfirmed)
            await otp.SendAsync(user.Id, OtpPurpose.RegisterEmail, OtpChannel.Email, user.Email!, ct);
    }

    // ---------- sign in / session ----------

    public async Task<AuthSession> LoginAsync(LoginRequest request, CancellationToken ct)
    {
        var user = await FindByIdentifierAsync(request.Identifier);
        var invalid = new AppException("invalid_credentials", "Mobile number, email or password is incorrect.", 401);
        if (user is null) throw invalid;

        if (await users.IsLockedOutAsync(user))
            throw new AppException("account_locked", "Too many failed attempts. Please try again in 15 minutes.", 429);

        if (!await users.CheckPasswordAsync(user, request.Password))
        {
            await users.AccessFailedAsync(user);
            throw invalid;
        }
        await users.ResetAccessFailedCountAsync(user);

        if (user.SuspendedAt is not null)
            throw new AppException("account_suspended", "Your account has been suspended. Please contact support.", 403);

        if (!user.PhoneNumberConfirmed || !user.EmailConfirmed)
            throw new AppException("not_verified", "Please verify your mobile number and email to continue.", 403,
                new Dictionary<string, object?> { ["registrationId"] = user.Id });

        var reactivated = false;
        if (!user.IsActive)
        {
            user.IsActive = true;
            Succeeded(await users.UpdateAsync(user));
            reactivated = true;
        }
        return await IssueSessionAsync(user, reactivated, ct);
    }

    public async Task<AuthSession> RefreshAsync(string? refreshToken, CancellationToken ct)
    {
        var invalid = new AppException("invalid_refresh", "Your session has expired. Please sign in again.", 401);
        if (string.IsNullOrEmpty(refreshToken)) throw invalid;

        var now = time.GetUtcNow();
        var stored = await db.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == TokenService.Hash(refreshToken), ct);
        if (stored is null) throw invalid;

        if (stored.RevokedAt is not null)
        {
            // A rotated-out token was presented again: treat as theft and end every session of this user.
            await RevokeAllAsync(stored.UserId, ct);
            throw invalid;
        }
        if (stored.ExpiresAt <= now) throw invalid;

        var user = await users.FindByIdAsync(stored.UserId.ToString());
        if (user is null || !user.IsActive || await users.IsLockedOutAsync(user)) throw invalid;

        stored.RevokedAt = now;
        return await IssueSessionAsync(user, reactivated: false, ct);
    }

    public async Task LogoutAsync(string? refreshToken, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(refreshToken)) return;
        var stored = await db.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == TokenService.Hash(refreshToken), ct);
        if (stored is { RevokedAt: null })
        {
            stored.RevokedAt = time.GetUtcNow();
            await db.SaveChangesAsync(ct);
        }
    }

    // ---------- passwords ----------

    public async Task ForgotPasswordAsync(ForgotPasswordRequest request, CancellationToken ct)
    {
        // Always succeeds from the caller's point of view, so the endpoint cannot be used to discover accounts.
        var user = await FindByIdentifierAsync(request.Identifier);
        if (user is null || !user.PhoneNumberConfirmed || !user.EmailConfirmed) return;

        try
        {
            if (IsEmail(request.Identifier)) await otp.SendAsync(user.Id, OtpPurpose.PasswordReset, OtpChannel.Email, user.Email!, ct);
            else await otp.SendAsync(user.Id, OtpPurpose.PasswordReset, OtpChannel.Sms, user.PhoneNumber!, ct);
        }
        catch (AppException e) when (e.Code is "otp_limit" or "otp_too_soon") { /* stay silent */ }
    }

    public async Task ResetPasswordAsync(ResetPasswordRequest request, CancellationToken ct)
    {
        var user = await FindByIdentifierAsync(request.Identifier)
            ?? throw new AppException("otp_invalid", "That code is not correct or has expired.");

        var viaEmail = IsEmail(request.Identifier);
        await otp.VerifyAllAsync(user.Id,
            [new OtpCheck(OtpPurpose.PasswordReset, viaEmail ? OtpChannel.Email : OtpChannel.Sms, viaEmail ? user.Email! : user.PhoneNumber!, request.Code)], ct);

        var token = await users.GeneratePasswordResetTokenAsync(user);
        Succeeded(await users.ResetPasswordAsync(user, token, request.NewPassword));
        await users.ResetAccessFailedCountAsync(user);
        await RevokeAllAsync(user.Id, ct);
    }

    public async Task ChangePasswordAsync(Guid userId, ChangePasswordRequest request, CancellationToken ct)
    {
        var user = await users.FindByIdAsync(userId.ToString()) ?? throw new AppException("not_found", "Account not found.", 404);
        var result = await users.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword);
        if (!result.Succeeded)
        {
            if (result.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.PasswordMismatch)))
                throw new AppException("wrong_password", "Your current password is not correct.", 400);
            Succeeded(result);
        }
        await RevokeAllAsync(userId, ct);
    }

    // ---------- account ----------

    public async Task DeactivateAsync(Guid userId, CancellationToken ct)
    {
        var user = await users.FindByIdAsync(userId.ToString()) ?? throw new AppException("not_found", "Account not found.", 404);
        user.IsActive = false;
        Succeeded(await users.UpdateAsync(user));
        await RevokeAllAsync(userId, ct);
    }

    public async Task<CurrentUser> GetCurrentUserAsync(Guid userId, CancellationToken ct)
    {
        var user = await users.FindByIdAsync(userId.ToString()) ?? throw new AppException("not_found", "Account not found.", 404);
        return await ToCurrentUserAsync(user, ct);
    }

    // ---------- helpers ----------

    private async Task<AuthSession> IssueSessionAsync(AppUser user, bool reactivated, CancellationToken ct)
    {
        var current = await ToCurrentUserAsync(user, ct);
        var (access, accessExpires) = tokens.CreateAccessToken(user.Id, current.Roles);
        var (refresh, refreshExpires) = tokens.CreateRefreshToken(user.Id);
        await db.SaveChangesAsync(ct);
        return new AuthSession(new AuthResponse(access, accessExpires, current, reactivated), refresh, refreshExpires);
    }

    private async Task<CurrentUser> ToCurrentUserAsync(AppUser user, CancellationToken ct)
    {
        var roles = await users.GetRolesAsync(user);
        var basics = await db.MemberProfiles.AsNoTracking().Where(p => p.UserId == user.Id)
            .Select(p => p.FirstName != null && p.LastName != null && p.Gender != null && p.DateOfBirth != null
                         && p.MaritalStatus != null && p.MotherTongueId != null && p.HeightCm != null)
            .FirstOrDefaultAsync(ct);
        return new CurrentUser(user.Id, user.Email!, user.PhoneNumber!, [.. roles], basics);
    }

    private async Task RevokeAllAsync(Guid userId, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        await db.RefreshTokens.Where(t => t.UserId == userId && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), ct);
    }

    private async Task<AppUser?> FindByIdentifierAsync(string identifier)
    {
        if (IsEmail(identifier)) return await users.FindByEmailAsync(identifier.Trim().ToLowerInvariant());
        var phone = PhoneNumbers.Normalize(identifier);
        return phone is null ? null : await users.FindByNameAsync(phone);
    }

    private static bool IsEmail(string identifier) => identifier.Contains('@', StringComparison.Ordinal);

    private static void Succeeded(IdentityResult result)
    {
        if (result.Succeeded) return;
        var first = result.Errors.First();
        var weak = first.Code.StartsWith("Password", StringComparison.Ordinal);
        throw new AppException(weak ? "weak_password" : "invalid_request", first.Description);
    }
}
