namespace FishNovel.Models
{
    public class Book
    {
        public string Title { get; set; } = string.Empty;
        public string FilePath { get; set; } = string.Empty;
        public long CurrentPosition { get; set; } = 0;
        public double Progress { get; set; } = 0.0;
    }
}
