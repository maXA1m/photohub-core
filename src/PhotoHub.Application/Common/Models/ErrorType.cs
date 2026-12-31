namespace PhotoHub.Application.Common.Models;

public enum ErrorType
{
    Validation = 0,
    NotFound = 1,
    Forbidden = 2,
    Conflict = 3,
    Unauthorized = 4,
}
