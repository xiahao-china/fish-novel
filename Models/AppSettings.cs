using System.Collections.Generic;

namespace FishNovel.Models
{
    public class AppSettings
    {
        public List<Book> Bookshelf { get; set; } = new List<Book>();
        public int CurrentBookIndex { get; set; } = -1;
        public double FontSize { get; set; } = 14.0;
        public string FontColor { get; set; } = "#FFFFFF"; // Default white
        public string BackgroundColor { get; set; } = "#01000000"; // Almost transparent
        public double WindowWidth { get; set; } = 620;
        public int CharsPerLine { get; set; } = 50;
        public double WindowLeft { get; set; } = 300;
        public double WindowTop { get; set; } = -1; // -1 means auto calc taskbar
    }
}
