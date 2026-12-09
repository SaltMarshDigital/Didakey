namespace LearnGreekAPI.Models.Data;

public class User
{
    public Guid Id { get; set; }
    public string Username { get; set; } = string.Empty;

    /// <summary>
    /// Trimmed, lower-cased <see cref="Username"/>. Unique in the database so that
    /// two accounts cannot differ only by case. Set it with
    /// <c>UserService.NormalizeUsername</c>; lookups compare against this column.
    /// </summary>
    public string NormalizedUsername { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
