
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace EcommerceStore.Models
{
    public class Address
    {
        [Key]
        public int AddressId { get; set; }

        public int UserId { get; set; }

        [Required]
        public string FullAddress { get; set; }

        [Required]
        public string City { get; set; }

        public string PostalCode { get; set; }

        public string Country { get; set; }

        [ForeignKey("UserId")]
        public virtual User User { get; set; }
    }
}

