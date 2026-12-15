using Microsoft.EntityFrameworkCore;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Core;
using SOPMODEL.Entities.Identity;
using SOPMODEL.Entities.MasterData;

namespace SOPDB.Persistence;

public partial class ApplicationDbContext
{
    public DbSet<UserCompanyAccess> UserCompanyAccesses => Set<UserCompanyAccess>();
    public DbSet<UserBranchAccess> UserBranchAccesses => Set<UserBranchAccess>();
    public DbSet<UserBusinessPartnerAccess> UserBusinessPartnerAccesses => Set<UserBusinessPartnerAccess>();

    private static void ConfigureUserAccessLists(ModelBuilder builder)
    {
        Configure<UserCompanyAccess, Company>(nameof(UserCompanyAccess.CompanyId));
        Configure<UserBranchAccess, Branch>(nameof(UserBranchAccess.BranchId));
        Configure<UserBusinessPartnerAccess, BusinessPartner>(nameof(UserBusinessPartnerAccess.BusinessPartnerId));

        void Configure<TEntry, TTarget>(string targetKey)
            where TEntry : class where TTarget : class
        {
            var entity = builder.Entity<TEntry>();
            entity.HasKey("UserId", targetKey);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey("UserId").OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<TTarget>().WithMany().HasForeignKey(targetKey).OnDelete(DeleteBehavior.Restrict);
        }
    }
}
