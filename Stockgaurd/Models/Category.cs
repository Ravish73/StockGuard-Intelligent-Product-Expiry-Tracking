using System.ComponentModel.DataAnnotations;

namespace Stockguard.Models
{
    public class Category
    {
        [ Key  ] 
        public int CategoryId { get; set; }

        [Required]
        [MaxLength(100)]
        public string CategoryName {  get; set; } = string.Empty;

    }
}
