namespace MGT2_OverhaulMod.Systems.AIResearch.Departments
{
    public enum DepartmentIdentityResolution
    {
        None,
        Valid,
        Invalid
    }

    public sealed class AIResearchDepartmentRecord
    {
        public int RoomId { get; private set; }
        public int PhysicalRoomType { get; private set; }
        public string Kind { get; private set; }
        public int SchemaVersion { get; private set; }

        public AIResearchDepartmentRecord(int roomId, int physicalRoomType, string kind, int schemaVersion)
        {
            RoomId = roomId;
            PhysicalRoomType = physicalRoomType;
            Kind = kind;
            SchemaVersion = schemaVersion;
        }
    }

    public sealed class DepartmentRoomSnapshot
    {
        public int RoomId { get; }
        public int PhysicalRoomType { get; }

        public DepartmentRoomSnapshot(int roomId, int physicalRoomType)
        {
            RoomId = roomId;
            PhysicalRoomType = physicalRoomType;
        }
    }
}
