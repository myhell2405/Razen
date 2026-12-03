namespace SIM.GeprekRazen.Application.Exceptions;

public sealed class BranchAccessDeniedException(string message) : Exception(message);
