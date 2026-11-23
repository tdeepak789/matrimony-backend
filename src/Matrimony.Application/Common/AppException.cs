namespace Matrimony.Application.Common;

/// <summary>
/// An expected, user-facing failure. Mapped to an RFC 9457 problem response with a stable
/// <see cref="Code"/> the web app can switch on (for example <c>otp_invalid</c>).
/// </summary>
public class AppException(string code, string message, int status = 400, IDictionary<string, object?>? extensions = null) : Exception(message)
{
    public string Code { get; } = code;
    public int Status { get; } = status;
    public IDictionary<string, object?>? Extensions { get; } = extensions;
}
