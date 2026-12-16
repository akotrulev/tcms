namespace Tcms.Http;

/// <summary>
/// What <see cref="PatchBody.As{T}"/> throws when the body cannot be read as the endpoint's shape. The
/// endpoint translates it into a 400 <c>Problem</c> where it answers: a 400 whose body is not this API's
/// <c>Problem</c> is a shape no client parses.
/// </summary>
public sealed class MalformedBodyException : Exception
{
    private const string Unreadable = "The request body could not be read.";

    public MalformedBodyException()
        : base(Unreadable)
    {
    }

    public MalformedBodyException(Exception innerException)
        : base(Unreadable, innerException)
    {
    }
}
