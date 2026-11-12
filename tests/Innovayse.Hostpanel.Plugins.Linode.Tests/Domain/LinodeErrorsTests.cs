using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Linode.Domain;
using Innovayse.Hostpanel.Plugins.Linode.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Linode.Domain.Exceptions;

namespace Innovayse.Hostpanel.Plugins.Linode.Tests.Domain;

/// <summary>
/// What an error answer of the platform means.
/// </summary>
public sealed class LinodeErrorsTests
{
    /// <summary>
    /// The platform's own not found is a failure of its kind.
    /// </summary>
    [Fact]
    public void Classify_NotFoundWithItsOwnReason_IsNotFound()
    {
        Assert.Equal(LinodeFailure.NotFound, LinodeErrors.Classify(HttpStatusCode.NotFound, ["Not found"]));
    }

    /// <summary>
    /// A not found with another reason, several errors or none is not classified.
    /// </summary>
    /// <param name="reason">The reason.</param>
    [Theory]
    [InlineData("not found")]
    [InlineData("Not found: web-0142")]
    [InlineData("")]
    public void Classify_NotFoundWithAnotherReason_IsNull(string reason)
    {
        Assert.Null(LinodeErrors.Classify(HttpStatusCode.NotFound, [reason]));
        Assert.Null(LinodeErrors.Classify(HttpStatusCode.NotFound, ["Not found", "Not found"]));
        Assert.Null(LinodeErrors.Classify(HttpStatusCode.NotFound, []));
        Assert.Null(LinodeErrors.Classify(HttpStatusCode.NotFound, null));
    }

    /// <summary>
    /// A refused token is an access failure whatever the reason says, as long as the body has the platform's shape.
    /// </summary>
    /// <param name="status">The status.</param>
    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    public void Classify_UnauthorizedOrForbidden_IsAccessDeniedOnlyForTheErrorShape(HttpStatusCode status)
    {
        Assert.Equal(LinodeFailure.AccessDenied, LinodeErrors.Classify(status, ["any reason"]));
        Assert.Null(LinodeErrors.Classify(status, null));
    }

    /// <summary>
    /// Every other status is not classified, so the caller throws.
    /// </summary>
    /// <param name="status">The status.</param>
    [Theory]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public void Classify_OtherStatus_IsNull(HttpStatusCode status)
    {
        Assert.Null(LinodeErrors.Classify(status, ["Not found"]));
    }

    /// <summary>
    /// A bad request is a failure only when the call names what it means, whatever the reason says, and only for the
    /// platform's error shape.
    /// </summary>
    [Fact]
    public void Classify_BadRequestOnACallThatNamesItsMeaning_IsThatFailureForTheErrorShapeOnly()
    {
        Assert.Equal(
            LinodeFailure.PasswordRejected,
            LinodeErrors.Classify(HttpStatusCode.BadRequest, ["any reason"], LinodeFailure.PasswordRejected));
        Assert.Null(LinodeErrors.Classify(HttpStatusCode.BadRequest, null, LinodeFailure.PasswordRejected));
        Assert.Null(LinodeErrors.Classify(HttpStatusCode.BadRequest, [], LinodeFailure.PasswordRejected));
    }

    /// <summary>
    /// The meaning a call gives to a bad request does not leak into any other status.
    /// </summary>
    /// <param name="status">The status.</param>
    [Theory]
    [InlineData(HttpStatusCode.Conflict)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public void Classify_OtherStatusOnACallThatNamesAMeaningForBadRequest_IsNull(HttpStatusCode status)
    {
        Assert.Null(LinodeErrors.Classify(status, ["any reason"], LinodeFailure.PasswordRejected));
    }

    /// <summary>
    /// The kind follows the status.
    /// </summary>
    [Fact]
    public void KindOf_DistinguishesRateLimitServerErrorAndTheRest()
    {
        Assert.Equal(LinodeApiFailureKind.RateLimited, LinodeErrors.KindOf(HttpStatusCode.TooManyRequests));
        Assert.Equal(LinodeApiFailureKind.ServerError, LinodeErrors.KindOf(HttpStatusCode.BadGateway));
        Assert.Equal(LinodeApiFailureKind.Unexpected, LinodeErrors.KindOf(HttpStatusCode.Conflict));
    }

    /// <summary>
    /// An access failure and a refused password become refusals; a missing resource where it is not expected is thrown.
    /// </summary>
    [Fact]
    public void ToRefusal_AccessDeniedAndPasswordRejectedAreRefusalsAndNotFoundIsThrown()
    {
        Assert.Equal(PanelRefusalReason.AccessDenied, LinodeErrors.ToRefusal(LinodeFailure.AccessDenied));
        Assert.Equal(PanelRefusalReason.PasswordRejected, LinodeErrors.ToRefusal(LinodeFailure.PasswordRejected));
        Assert.Throws<LinodeApiException>(() => LinodeErrors.ToRefusal(LinodeFailure.NotFound));
    }

    /// <summary>
    /// The failures have the explicit values the plugin documents.
    /// </summary>
    [Fact]
    public void Failures_HaveExplicitValues()
    {
        Assert.Equal(1, (int)LinodeFailure.NotFound);
        Assert.Equal(2, (int)LinodeFailure.AccessDenied);
        Assert.Equal(3, (int)LinodeFailure.PasswordRejected);
    }

    /// <summary>
    /// The kinds have the explicit values the plugin documents.
    /// </summary>
    [Fact]
    public void FailureKinds_HaveExplicitValues()
    {
        Assert.Equal(1, (int)LinodeApiFailureKind.Unexpected);
        Assert.Equal(2, (int)LinodeApiFailureKind.RateLimited);
        Assert.Equal(3, (int)LinodeApiFailureKind.ServerError);
        Assert.Equal(4, (int)LinodeApiFailureKind.Unreachable);
        Assert.Equal(5, (int)LinodeApiFailureKind.TimedOut);
        Assert.Equal(6, (int)LinodeApiFailureKind.Unsettled);
    }
}
