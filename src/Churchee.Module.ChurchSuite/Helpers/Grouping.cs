namespace Churchee.Module.ChurchSuite.Helpers
{
    internal class Grouping
    {
        public string SourceId { get; set; }
        public int? Sequence { get; set; }
        public string Name { get; set; }
        public string Description { get; set; }
        public string LocationName { get; set; }
        public string LocationAddress { get; set; }
        public decimal? LocationLatitude { get; set; }
        public decimal? LocationLongitude { get; set; }
        public string ImageSmallUrl { get; set; }
        public string ImageMediumUrl { get; set; }
        public string ImageLargeUrl { get; set; }
        public bool Featured { get; set; }

        public override bool Equals(object obj)
        {
            return obj is Grouping grouping && SourceId == grouping.SourceId;
        }

        public override int GetHashCode()
        {
            return SourceId?.GetHashCode() ?? 0;
        }
    }
}
