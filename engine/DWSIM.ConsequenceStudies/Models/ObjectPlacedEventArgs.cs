using System;

namespace DWSIM.ConsequenceStudies.Models
{
    public class ObjectPlacedEventArgs : EventArgs
    {
        public EditMode PlacementType { get; set; }
        public object PlacedObject { get; set; }
    }
}
