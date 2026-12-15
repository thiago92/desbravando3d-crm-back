namespace Desbravando3dCRM.Domain.Entities;

public abstract class Entity<TId> where TId : notnull
{
    public TId Id { get; set; } = default!;
}
