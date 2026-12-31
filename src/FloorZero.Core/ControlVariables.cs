namespace FloorZero.Core;

// Environment variables that steer a session or what runs in it, one list for all who ask
public static class ControlVariables
{
    private static readonly string[] ConversationPrefixes = ["ANTHROPIC_", "CLAUDE_"];

    private static readonly string[] SessionPrefixes = [.. ConversationPrefixes, "OTEL_", "DISABLE_PROMPT_CACHING"];

    private static readonly string[] SessionNames =
    [
        "CLAUDECODE", "BETA_TRACING_ENDPOINT", "ENABLE_BETA_TRACING_DETAILED", "MCP_CLIENT_SECRET", "AWS_BEARER_TOKEN_BEDROCK",
        "MAX_THINKING_TOKENS", "DISABLE_COMPACT", "DISABLE_AUTO_COMPACT", "ENABLE_TOOL_SEARCH", "ENABLE_CLAUDEAI_MCP_SERVERS",
        "API_TIMEOUT_MS", "DEBUG",
    ];

    // Which program runs, or what it loads at its start
    private static readonly string[] ProgramPrefixes =
        [.. ConversationPrefixes, "GIT_", "GH_", "LD_", "FLOORZERO_", "DOTNET_", "CORECLR_", "COMPLUS_", "COMPlus_", "BASH_"];

    private static readonly string[] ProgramNames =
        ["PATH", "BASH_ENV", "ENV", "CDPATH", "IFS", "HOME", "TMPDIR", "TEMP", "TMP", "SHELLOPTS", "PS4", "NODE_OPTIONS"];

    // Where the conversation passes through and whom it trusts, the CEO may set these himself
    private static readonly string[] RouteNames =
    [
        "HTTP_PROXY", "HTTPS_PROXY", "ALL_PROXY", "NO_PROXY", "NODE_EXTRA_CA_CERTS", "NODE_TLS_REJECT_UNAUTHORIZED",
        "SSL_CERT_FILE", "SSL_CERT_DIR",
    ];

    // Where an interpreter loads code from, a command of an agent may set these
    private static readonly string[] ModuleNames =
        ["PYTHONPATH", "PYTHONSTARTUP", "PYTHONHOME", "PERL5OPT", "PERL5LIB", "RUBYOPT", "RUBYLIB", "NODE_PATH"];

    private static readonly string[] Harmless =
        ["DOTNET_NOLOGO", "DOTNET_CLI_TELEMETRY_OPTOUT", "DOTNET_ENVIRONMENT", "DOTNET_CLI_UI_LANGUAGE"];

    // What a claude process must not inherit
    public static bool SteersSession(string name) =>
        Matches(name, SessionPrefixes, SessionNames, StringComparison.OrdinalIgnoreCase);

    // Refused in the settings of a repo only
    public static bool SteersRepo(string name) =>
        RouteNames.Contains(name, StringComparer.OrdinalIgnoreCase) || ModuleNames.Contains(name, StringComparer.OrdinalIgnoreCase);

    public static bool SteersPrograms(string name, StringComparison comparison) =>
        !Harmless.Contains(name, StringComparer.FromComparison(comparison)) && Matches(name, ProgramPrefixes, ProgramNames, comparison);

    private static bool Matches(string name, string[] prefixes, string[] names, StringComparison comparison) =>
        prefixes.Any(prefix => name.StartsWith(prefix, comparison)) || names.Contains(name, StringComparer.FromComparison(comparison));
}
