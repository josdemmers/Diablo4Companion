using System.Drawing;

namespace D4Companion.Entities
{
    public class ItemAspectLocationDescriptor
    {
        public double Score { get; set; }
        public Rectangle Location { get; set; } = Rectangle.Empty;
        public string Name { get; set; } = string.Empty;
    }
}
