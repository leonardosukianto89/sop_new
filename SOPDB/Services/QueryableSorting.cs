using System.Linq.Expressions;

namespace SOPDB.Services;

public static class QueryableSorting
{
    public static IQueryable<T> OrderByProperty<T>(this IQueryable<T> query, string property, bool descending)
    {
        var parameter = Expression.Parameter(typeof(T), "row");
        var member = Expression.Property(parameter, property);
        var selector = Expression.Lambda(member, parameter);
        var name = descending ? nameof(Queryable.OrderByDescending) : nameof(Queryable.OrderBy);
        return (IQueryable<T>)typeof(Queryable).GetMethods().Single(x => x.Name == name && x.GetParameters().Length == 2)
            .MakeGenericMethod(typeof(T), member.Type).Invoke(null, [query, selector])!;
    }
}
