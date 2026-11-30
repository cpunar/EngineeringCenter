namespace EngineeringCenter.Api.Dtos
{
    public class DepartmentResponse
    {
        public int Id { get; set; }
        public string Code { get; set; } = string.Empty;
        public string NameAr { get; set; } = string.Empty;
        public bool IsActive { get; set; }
    }
}