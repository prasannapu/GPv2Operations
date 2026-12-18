namespace IncidentIntelligence.Api.Authentication;

public enum AuthenticationMode
{
    Local,
    Supabase
}

public sealed record AuthenticationModeOptions(AuthenticationMode Mode);
