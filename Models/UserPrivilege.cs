using System.ComponentModel.DataAnnotations;

namespace RajFabAPI.Models
{
    public class UserPrivilege
    {
        public Guid UserId { get; set; }
        public Guid PrivilegeId { get; set; }
        public Guid? UserId1 { get; set; }
    }
}
