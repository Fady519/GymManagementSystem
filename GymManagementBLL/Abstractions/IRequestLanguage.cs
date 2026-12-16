namespace GymManagementBLL.Abstractions
{
    /// <summary>
    /// The language of the page the current request came from ("en" / "ar"), sent by the web app in the
    /// X-UI-Language header. Null outside a request or when the header is missing.
    /// Used for people who have no language of their own yet, e.g. an account created from an invite.
    /// </summary>
    public interface IRequestLanguage
    {
        string? Current { get; }
    }
}
