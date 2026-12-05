using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace YamStudio.Belfast.WebApi.Models;

public class ExpenseCategory : INamedLookup
{
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int ExpenseCategoryID { get; set; }
    [StringLength(64)]
    public required string DisplayName { get; set; }
    [StringLength(256)]
    public required string Description { get; set; }
    public ExpenseNecessity Necessity { get; set; }
}
