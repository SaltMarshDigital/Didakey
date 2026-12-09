namespace LearnGreekAPI.Services;

/// <summary>
/// Thrown by <see cref="IUserService.CreateUser"/> when another account already
/// holds the same username, ignoring case and surrounding whitespace.
/// </summary>
public class DuplicateUsernameException : Exception
{
    public DuplicateUsernameException(string username, Exception? innerException = null)
        : base($"Username '{username}' already exists.", innerException)
    {
    }
}
