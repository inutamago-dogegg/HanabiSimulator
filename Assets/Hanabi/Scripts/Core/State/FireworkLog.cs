using System;
using System.Collections.Generic;

namespace Hanabi.Core
{
    [Serializable]
    public sealed class FireworkLog
    {
        [Serializable]
        public sealed class Entry
        {
            public string id;
            public int count;
            public long firstSeenUtcTicks;
            public DateTime FirstSeenUtc => new DateTime(firstSeenUtcTicks, DateTimeKind.Utc);
        }

        // List order preserves first sightings through Unity serialization.
        public List<Entry> entries = new List<Entry>();

        public void Record(string id, DateTime utc)
        {
            if (string.IsNullOrEmpty(id) || utc.Kind != DateTimeKind.Utc)
                throw new ArgumentException("A firework id and a UTC timestamp are required.");

            var entry = entries.Find(item => item.id == id);
            if (entry == null)
            {
                entry = new Entry { id = id, firstSeenUtcTicks = utc.Ticks };
                entries.Add(entry);
            }
            entry.count++;
        }
    }
}
