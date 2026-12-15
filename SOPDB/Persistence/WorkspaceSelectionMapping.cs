using Microsoft.EntityFrameworkCore;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Core;
using SOPMODEL.Entities.Identity;

namespace SOPDB.Persistence;

public partial class ApplicationDbContext
{
    public DbSet<UserWorkspaceSelection> UserWorkspaceSelections => Set<UserWorkspaceSelection>();
    public Guid? ActiveCompanyId { get; private set; }
    public Guid? ActiveBranchId { get; private set; }

    private static void ConfigureWorkspaceSelection(ModelBuilder builder)
    {
        builder.Entity<UserWorkspaceSelection>(e =>
        {
            e.HasKey(x => x.UserId);e.Property(x => x.Version).IsConcurrencyToken();
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Branch>().WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
