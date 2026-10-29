using Seramik.Domain.Common;

namespace Seramik.Domain.Modules.Favorites;

public class Favorite : BaseEntity
{
    public Guid UserId { get; set; }
    public Guid ProductId { get; set; }
}
