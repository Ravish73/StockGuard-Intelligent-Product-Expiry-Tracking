namespace Stockgaurd.DTO
{
    public class ManageRoles
    {
        public string UserId { get; set; }
        public string Email { get; set; }
        public List<RoleCheckBox> Roles { get; set; }
    }
}
