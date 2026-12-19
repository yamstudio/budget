using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace YamStudio.Belfast.WebApi.Models;

/// <summary>A node of the owner's tree of what to hold, up to <see cref="MaxDepth"/> levels (docs/portfolio-design.md, 5.1).</summary>
public class AssetCategory
{
    public const int MaxDepth = 3;

    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public int AssetCategoryID { get; set; }
    public int? ParentID { get; set; }
    [StringLength(64)]
    public required string Name { get; set; }
    public int SortOrder { get; set; }
}
