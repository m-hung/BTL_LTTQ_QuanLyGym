using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace QuanLyGym.DAL.Entities
{
    public class NotificationRead
    {
        [Key]
        public int NotificationReadID { get; set; }

        public int NotificationID { get; set; }
        [ForeignKey("NotificationID")]
        public Notification? Notification { get; set; }

        public int AccountID { get; set; }
        [ForeignKey("AccountID")]
        public Account? Account { get; set; }

        public DateTime ReadAt { get; set; } = DateTime.Now;
    }
}
