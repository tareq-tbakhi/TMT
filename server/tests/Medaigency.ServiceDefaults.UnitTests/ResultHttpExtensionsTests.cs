using Medaigency.ServiceDefaults;
using Medaigency.SharedKernel;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Medaigency.ServiceDefaults.UnitTests;

public sealed class ResultHttpExtensionsTests
{
    [Fact]
    public void Success_without_a_value_is_204() =>
        Assert.IsType<NoContent>(Result.Success().ToHttpResult());

    [Theory]
    [InlineData(Error.NotFoundCode, StatusCodes.Status404NotFound)]
    [InlineData(Error.ConflictCode, StatusCodes.Status409Conflict)]
    [InlineData(Error.ValidationCode, StatusCodes.Status400BadRequest)]
    public void Errors_map_to_problem_status_codes(string code, int expected)
    {
        var error = code switch
        {
            Error.NotFoundCode => Error.NotFound,
            Error.ConflictCode => Error.Conflict("conflict"),
            _ => Error.Validation("invalid"),
        };

        Assert.Equal(expected, Assert.IsType<ProblemHttpResult>(Result.Failure(error).ToHttpResult()).StatusCode);
    }
}
