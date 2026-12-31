namespace Identity.Api.Infrastructure;

/// <summary>Réponse unique à un compte suspendu, à la connexion comme pendant une session ouverte.</summary>
public static class SuspendedAccount
{
    public const string Message =
        "Votre compte est suspendu. Pour toute réclamation, merci de contacter contact@romainmurier.com.";

    public static IResult Response() => Results.Json(new { message = Message }, statusCode: StatusCodes.Status403Forbidden);
}
