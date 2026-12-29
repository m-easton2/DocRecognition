using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace StratusDocRecognition.Server.DocumentRecognition
{
    /// <summary>
    /// Turns the DocumentRecognition client's exceptions into HTTP problem responses so the browser never deals with the
    /// library. The status codes are what the UI keys its behaviour on:
    ///   Credentials   -> 502  "WebSync rejected this application's credentials. Contact support." (do not retry)
    ///   Conflict      -> 409  "already handled" message, then reload the list
    ///   Validation    -> 400  show the (readable) message
    ///   FileNotFound  -> 404  Document tab: "The original file is no longer stored"
    ///   FileTooLarge  -> 413  the upload row shows Failed with the message
    ///   anything else -> 502  notification with the message; keep the current grid data
    /// </summary>
    public class DocumentRecognitionExceptionFilter : IExceptionFilter
    {
        private readonly ILogger<DocumentRecognitionExceptionFilter> _logger;

        public DocumentRecognitionExceptionFilter(ILogger<DocumentRecognitionExceptionFilter> logger) => _logger = logger;

        public void OnException(ExceptionContext context)
        {
            var (status, title, expected) = context.Exception switch
            {
                DocumentRecognitionCredentialsException => (StatusCodes.Status502BadGateway, "WebSync rejected this application's credentials. Contact support.", false),
                DocumentRecognitionConflictException => (StatusCodes.Status409Conflict, "This document was already handled by another user.", true),
                DocumentRecognitionValidationException => (StatusCodes.Status400BadRequest, "The request could not be accepted.", true),
                DocumentRecognitionFileNotFoundException => (StatusCodes.Status404NotFound, "The original file is no longer stored.", true),
                DocumentRecognitionFileTooLargeException => (StatusCodes.Status413PayloadTooLarge, "The file is too large.", true),
                // The on-premise connector (or SAP behind it) can't be reached: the pickers, prices and Approve say so.
                SapUnavailableException => (StatusCodes.Status503ServiceUnavailable, "SAP cannot be reached right now", true),
                OperationCanceledException => (StatusCodes.Status499ClientClosedRequest, "The request was cancelled.", true),
                _ => (StatusCodes.Status502BadGateway, "Document recognition service error.", false)
            };

            // Expected outcomes are normal business results, not faults.
            if (expected)
                _logger.LogInformation("{Type}: {Message}", context.Exception.GetType().Name, context.Exception.Message);
            else
                _logger.LogError(context.Exception, "Document recognition call failed");

            // The UI shows the exception message for everything except credential failures, where the fixed title is
            // enough and the underlying detail (which could mention the connection) is kept out of the response.
            context.Result = new ObjectResult(new ProblemDetails
            {
                Status = status,
                Title = title,
                Detail = context.Exception is DocumentRecognitionCredentialsException ? null : context.Exception.Message
            })
            { StatusCode = status };

            context.ExceptionHandled = true;
        }
    }
}
