namespace GradeX.Application.Common;

/// <summary>Expected failures with a message that is safe to show to the user. The API maps each to a status code.</summary>
public abstract class AppException(string message) : Exception(message);

/// <summary>401: the caller is not (or no longer) authenticated.</summary>
public sealed class AuthenticationFailedException(string message) : AppException(message);

/// <summary>403: authenticated, but not allowed.</summary>
public sealed class ForbiddenException(string message = "You do not have permission to do this.") : AppException(message);

/// <summary>404.</summary>
public sealed class NotFoundException(string what) : AppException($"{what} was not found.");

/// <summary>409: conflicts with the current state of the data.</summary>
public sealed class ConflictException(string message) : AppException(message);

/// <summary>422: a business rule does not allow the operation.</summary>
public sealed class BusinessRuleException(string message) : AppException(message);

/// <summary>503: an outside service is busy or out of reach; the same request may work later.</summary>
public sealed class ServiceBusyException(string message) : AppException(message);
