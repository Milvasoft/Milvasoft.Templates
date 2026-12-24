using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Milvasoft.Core.Utils.Constants;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Milvonion.Application.Utils.Extensions;

/// <summary>
/// Contains extension methods for the Milvonion.
/// </summary>
public static partial class MilvonionExtensions
{
    /// <summary>
    /// Gets current environment.
    /// </summary>
    /// <returns></returns>
    public static string GetCurrentEnvironment() => Environment.GetEnvironmentVariable("MILVA_ENV") ?? string.Empty;

    /// <summary>
    /// <c>MILVA_ENV</c> values that are explicitly not production. Anything else (missing, empty, misspelled, "prod",
    /// "production") counts as production, so a deployment that forgets the variable fails closed.
    /// </summary>
    private static readonly string[] _nonProductionEnvironments = ["dev", "local", "test"];

    /// <summary>
    /// <c>MILVA_ENV</c> values of a developer's own machine (or the integration tests). Only these open the developer tools.
    /// </summary>
    private static readonly string[] _developerEnvironments = ["dev", "local"];

    /// <summary>
    /// Checks if the current environment is production. Fails closed: true unless <c>MILVA_ENV</c> is explicitly one of
    /// the known non-production values (dev, local, test).
    /// </summary>
    /// <returns></returns>
    public static bool IsCurrentEnvProduction() => IsProductionEnvironment(GetCurrentEnvironment());

    /// <summary>
    /// <see cref="IsCurrentEnvProduction"/> for the given <c>MILVA_ENV</c> value.
    /// </summary>
    /// <param name="milvaEnvironment"></param>
    /// <returns></returns>
    public static bool IsProductionEnvironment(string milvaEnvironment) => !_nonProductionEnvironments.Contains(NormalizeEnvironment(milvaEnvironment));

    /// <summary>
    /// The developer tools (the Developer controller: database reset, seed, init, export and import) are open only on a
    /// developer machine: <c>MILVA_ENV</c> is dev or local and the host runs in the ASP.NET Core Development environment.
    /// A deployed image runs in Production, so a wrong or missing <c>MILVA_ENV</c> alone cannot open them.
    /// </summary>
    /// <returns></returns>
    public static bool AreDeveloperToolsEnabled()
        => AreDeveloperToolsEnabled(GetCurrentEnvironment(), Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT"));

    /// <summary>
    /// <see cref="AreDeveloperToolsEnabled()"/> for the given <c>MILVA_ENV</c> and host environment name.
    /// </summary>
    /// <param name="milvaEnvironment"></param>
    /// <param name="hostEnvironment"></param>
    /// <returns></returns>
    public static bool AreDeveloperToolsEnabled(string milvaEnvironment, string hostEnvironment)
        => _developerEnvironments.Contains(NormalizeEnvironment(milvaEnvironment)) && string.Equals(hostEnvironment?.Trim(), "Development", StringComparison.OrdinalIgnoreCase);

    private static string NormalizeEnvironment(string environment) => (environment ?? string.Empty).Trim().ToLowerInvariant();

    /// <summary>
    /// Generates metadata for the request according to header.
    /// </summary>
    /// <param name="serviceProvider"></param>
    /// <returns></returns>
    public static bool GenerateMetadata(IServiceProvider serviceProvider)
    {
        var httpContextAccessor = serviceProvider.GetService<IHttpContextAccessor>();

        if (httpContextAccessor.HttpContext is null)
            return false;

        var exists = httpContextAccessor.HttpContext.Request.Headers.TryGetValue(GlobalConstant.GenerateMetadataHeaderKey, out var generateMetadata);

        return !string.IsNullOrWhiteSpace(generateMetadata) && exists && bool.Parse(generateMetadata);
    }

    /// <summary>
    /// Converts the input string to lowercase and removes diacritics (accents) from characters.
    /// </summary>
    /// <param name="input">The input string to be converted.</param>
    /// <returns>The converted string with lowercase letters and no diacritics.</returns>
    public static string ToLowerAndNonSpacingUnicode(this string input)
    {
        // Remove diacritics (accents) from characters
        string normalizedString = input.Normalize(NormalizationForm.FormD);
        char[] charArray = normalizedString.ToCharArray();
        var stringWithoutDiacriticsBuilder = new StringBuilder();

        foreach (char c in charArray)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                stringWithoutDiacriticsBuilder.Append(c);
            }
        }

        // Remove spaces and convert to lowercase
        string result = ReplaceAndToLowerRegex().Replace(stringWithoutDiacriticsBuilder.ToString(), "").ToLower();

        return result;
    }

    /// <summary>
    /// Calculates base 64 string length and returns whether it is valid.
    /// </summary>
    /// <param name="base64String"></param>
    /// <returns></returns>
    public static bool IsBase64StringValidLength(string base64String)
    {
        if (string.IsNullOrEmpty(base64String))
            return true;

        int base64StringLength = base64String.Length;

        int paddingCount;

        if (base64String.EndsWith('='))
        {
            paddingCount = base64String.EndsWith("==") ? 2 : 1;
        }
        else
        {
            paddingCount = base64String.EndsWith("==") ? 2 : 0;
        }

        long originalSize = (base64StringLength * 3 / 4) - paddingCount;

        double megabytes = (double)originalSize / (1024 * 1024);

        if (megabytes > 1)
            return false;

        return true;
    }

    /// <summary>
    /// Validates the base64 string by checking the file extension.
    /// </summary>
    /// <param name="base64String"></param>
    /// <returns></returns>
    public static bool IsBase64StringHasValidFileExtension(string base64String)
    {
        if (string.IsNullOrEmpty(base64String))
            return true;

        if (base64String.Contains("data:"))
        {
            var dataSection = base64String[..base64String.IndexOf(";base64")];

            if (dataSection.Contains(MimeTypeNames.ImageJpeg))
                return true;
            else if (dataSection.Contains(MimeTypeNames.ImagePng))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Determines whether the given string is a valid data uri base64 format.
    /// </summary>
    /// <param name="dataUri"></param>
    /// <returns></returns>
    public static bool IsValidDataUri(string dataUri) => DataUriRegex().IsMatch(dataUri);

    /// <summary>
    /// Converts data uri base64 string to plain text base64 string.
    /// </summary>
    /// <param name="dataUriBase64"></param>
    /// <returns></returns>
    public static byte[] DataUriToPlainText(string dataUriBase64)
    {
        if (string.IsNullOrEmpty(dataUriBase64))
            return [];

        var splitted = dataUriBase64.Split(";base64,");

        if (splitted.Length != 2)
            return [];

        var base64String = splitted[1];

        var array = Convert.FromBase64String(base64String);

        return array;
    }

    [GeneratedRegex(@"^data:(?<mediatype>[\w/+.-]+);base64,(?<data>[a-zA-Z0-9+/]+={0,2})$")]
    private static partial Regex DataUriRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex ReplaceAndToLowerRegex();

    [GeneratedRegex("^(ht|f)tp(s?)\\:\\/\\/[0-9a-zA-Z]([-.\\w]*[0-9a-zA-Z])*(:(0-9)*)*(\\/?)([a-zA-Z0-9\\-\\.\\?\\,\\'\\/\\\\\\+&%\\$#_]*)?$")]
    public static partial Regex UrlRegex();
}
