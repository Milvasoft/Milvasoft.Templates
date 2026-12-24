namespace Milvonion.Application.Utils.Models;

/// <summary>
/// Settings of the development seed (configuration section <see cref="SectionName"/>).
/// </summary>
public class DeveloperSeedOptions
{
    /// <summary>
    /// Configuration section of the options.
    /// </summary>
    public const string SectionName = "DeveloperSeed";

    /// <summary>
    /// Password of every user the development seed creates (the root user included). Set it with user secrets, never in a
    /// committed file. When it is empty the seed generates a random password and writes it to the console.
    /// </summary>
    public string Password { get; set; }
}
