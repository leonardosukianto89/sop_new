namespace SOPMODEL.Entities.Identity;

public sealed class UserCompanyAccess
{
    public Guid UserId { get; set; }
    public Guid CompanyId { get; set; }
}

public sealed class UserBranchAccess
{
    public Guid UserId { get; set; }
    public Guid BranchId { get; set; }
}

public sealed class UserBusinessPartnerAccess
{
    public Guid UserId { get; set; }
    public Guid BusinessPartnerId { get; set; }
}
