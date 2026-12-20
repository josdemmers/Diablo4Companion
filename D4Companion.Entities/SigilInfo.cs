namespace D4Companion.Entities
{
    public class SigilInfo
    {
        public string IdSno { get; set; } = string.Empty;
        public string IdName { get; set; } = string.Empty;

        public List<string> IdSnoList { get; set; } = new List<string>();
        public List<string> IdNameList { get; set; } = new List<string>();

        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string DungeonZoneInfo { get; set; } = string.Empty;
        public bool IsSeasonal { get; set; } = false;
        public string Type { get; set; } = string.Empty;
    }
}
