using System;
using System.Collections.Generic;

namespace GameZombie.Client
{
    /// <summary>
    /// A spoken line as rows that are read one after another while the voice goes on. So everybody who speaks needs one row,
    /// in whatever window, and two people at once need two.
    /// </summary>
    internal sealed class SubtitlePages
    {
        private const string Stops = ".,!?…;:";

        private readonly List<string> _pages = new List<string>();
        private int _letters;

        public int Count => _pages.Count;
        public string this[int page] => _pages[page];

        /// <param name="fits">Whether so much of the line fits into one row.</param>
        public void Set(string line, Predicate<string> fits)
        {
            _pages.Clear();
            _letters = 0;
            for (int cut = 0; cut >= 0;)
            {
                cut = fits(line) ? -1 : CutOf(line, fits);
                string page = cut < 0 ? line : line.Substring(0, cut);
                _pages.Add(page);
                _letters += page.Length;
                line = line.Substring(cut + 1);
            }
        }

        /// <summary>The page that is being spoken.</summary>
        /// <param name="share">How much of the line has been said, from 0 to 1.</param>
        public int At(float share)
        {
            int page = 0;
            for (float letters = share * _letters; page < _pages.Count - 1 && letters >= _pages[page].Length; page++) letters -= _pages[page].Length;
            return page;
        }

        /// <summary>
        /// The space where a row ends: behind the stop nearest to the middle when two rows are enough, or else as far right as
        /// it goes, behind a stop if that does not leave most of the row empty.
        /// </summary>
        /// <returns>-1 when not even the first word fits.</returns>
        private static int CutOf(string line, Predicate<string> fits)
        {
            int last = -1, stop = -1, middle = -1, apart = line.Length / 2;
            for (int at = line.IndexOf(' '); at > 0 && fits(line.Substring(0, at)); at = line.IndexOf(' ', at + 1))
            {
                last = at;
                if (Stops.IndexOf(line[at - 1]) < 0) continue;
                stop = at;
                int its = Math.Abs(line.Length - 2 * at);
                if (its < apart && fits(line.Substring(at + 1))) (middle, apart) = (at, its);
            }
            return middle > 0 ? middle : 2 * stop > last ? stop : last;
        }
    }
}
