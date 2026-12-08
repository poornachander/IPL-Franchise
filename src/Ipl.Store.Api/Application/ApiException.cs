using Microsoft.AspNetCore.Mvc;

namespace Ipl.Store.Api;

public sealed class ApiException : Exception
{
    public ApiException(int status, string title, string detail, IDictionary<string, object?>? errors = null)
        : base(detail)
    {
        Status = status;
        Title = title;
        Errors = errors;
    }

    public int Status { get; }
    public string Title { get; }
    public IDictionary<string, object?>? Errors { get; }
}
