namespace Kitbox.Lifetime;

public class LTError
{
    public class StackTraceEntry(string f, string lc, int ln)
    {
        public string File = f;
        public string LineContent = lc;
        public int LineNumber = ln;
    }

    public string Message { get; set; }
    [Obsolete("File only returns the last file path of the stack trace for compatibility reasons. Use StackTrace instead.")]
    public string File { get => StackTrace.Last().File; }
    [Obsolete("Line only returns the last line of the stack trace for compatibility reasons. Use StackTrace instead.")]
    public (string Content, int Number) Line { get => (StackTrace.Last().LineContent, StackTrace.Last().LineNumber); }
    public List<StackTraceEntry> StackTrace { get; set; }

    public LTError(string message, List<StackTraceEntry> stackTrace)
    {
        Message = message;
        StackTrace = stackTrace;
    }
    public LTError(string message) : this(message, []) { }
    public LTError(string message, string file, string lineContent, int lineNumber) : this(message, [new(file, lineContent, lineNumber)]) { }

    public static implicit operator LTError(string msg) => new(msg);
}
