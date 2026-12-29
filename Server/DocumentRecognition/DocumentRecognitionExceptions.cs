namespace StratusDocRecognition.Server.DocumentRecognition
{
    // TEMPORARY: these are the exception types the real DocumentRecognition client library throws (see "Errors" in the
    // UI specification). Replace with the library's own types when it arrives. The API layer maps each to an HTTP
    // status in DocumentRecognitionExceptionFilter, so the browser never deals with the library.

    /// <summary>WebSync rejected the CompanyGUID or ConnectorSecret. The UI must not retry.</summary>
    public class DocumentRecognitionCredentialsException : Exception
    {
        public DocumentRecognitionCredentialsException(string message = "WebSync rejected this application's credentials.") : base(message) { }
    }

    /// <summary>The document has already been handled by someone else (or is no longer in the expected state).</summary>
    public class DocumentRecognitionConflictException : Exception
    {
        public DocumentRecognitionConflictException(string message = "This document was already handled.") : base(message) { }
    }

    /// <summary>Required data is missing, or WebSync isn't set up to accept uploads. The message is readable.</summary>
    public class DocumentRecognitionValidationException : Exception
    {
        public DocumentRecognitionValidationException(string message) : base(message) { }
    }

    /// <summary>The original file is no longer stored.</summary>
    public class DocumentRecognitionFileNotFoundException : Exception
    {
        public DocumentRecognitionFileNotFoundException(string message = "The original file is no longer stored.") : base(message) { }
    }

    /// <summary>An uploaded file is bigger than WebSync accepts.</summary>
    public class DocumentRecognitionFileTooLargeException : Exception
    {
        public DocumentRecognitionFileTooLargeException(string message = "The file is too large.") : base(message) { }
    }
}
