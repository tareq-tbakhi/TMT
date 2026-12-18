using Medaigency.SharedKernel;
using Microsoft.AspNetCore.Http;

namespace Medaigency.ServiceDefaults;

/// <summary>Maps use-case results to HTTP responses, the same way in every service.</summary>
public static class ResultHttpExtensions
{
    public static IResult ToHttpResult(this Result result) =>
        result.IsSuccess ? Results.NoContent() : result.Error.ToProblem();

    public static IResult ToHttpResult<T>(this Result<T> result) =>
        result.IsSuccess ? Results.Ok(result.Value) : result.Error.ToProblem();

    public static IResult ToProblem(this Error error) =>
        Results.Problem(error.Message, statusCode: error.Code switch
        {
            Error.NotFoundCode => StatusCodes.Status404NotFound,
            Error.ConflictCode => StatusCodes.Status409Conflict,
            _ => StatusCodes.Status400BadRequest,
        });
}
