namespace SaveEditorWeb.Models
{
    public class UploadCheckResponse
    {
        public bool readyForFile { get; set; } = true;
    }

    public class UploadSaveResponse
    {
        public string? id { get; set; }
        public string? f { get; set; }
        public string? error { get; set; }
    }

    public class SavePayload
    {
        public List<string> names { get; set; } = new();
        public List<List<object>> data { get; set; } = new();
        public PayloadSummary summary { get; set; } = new();
    }

    public class PayloadSummary
    {
        public int editableCount { get; set; }
        public int numberCount { get; set; }
        public int booleanCount { get; set; }
        public int stringCount { get; set; }
        public int changedNumberCount { get; set; }
        public bool comparisonEnabled { get; set; }
    }

    public class PatchEntry
    {
        public string? path { get; set; }
        public object? value { get; set; }
    }

    public class SessionFile
    {
        public string Id { get; set; } = "";
        public string FileName { get; set; } = "";
        public string FilePath { get; set; } = "";
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public string DetectedFormat { get; set; } = "unknown";
    }
}