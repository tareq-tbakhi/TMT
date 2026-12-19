namespace Medaigency.Organizations.Domain;

public enum OrganizationType
{
    Ministry,
    Agency,
    Facility,
    FieldUnit,
    Ngo,
    CommunityGroup,
    PrivateProvider,

    /// <summary>A municipality or village council (هيئة محلية).</summary>
    LocalAuthority,

    /// <summary>A UN agency or international organisation, such as UNRWA or WFP.</summary>
    InternationalOrg,
}
