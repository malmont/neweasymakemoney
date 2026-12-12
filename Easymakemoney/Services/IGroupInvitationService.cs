using Newtonsoft.Json.Linq;

namespace Easymakemoney.Services
{
    /// <summary>Invitations à rejoindre un groupe et lien « même entreprise » (écran « Invitations du groupe », vignette groupe.invitations).</summary>
    public interface IGroupInvitationService
    {
        /// <summary>GET /api/site/group-invitations?locale=fr.</summary>
        Task<List<GroupInvitation>> GetInvitationsAsync();

        /// <summary>POST /api/site/group-invitations/{id}/accept?locale=fr { consent, sameCompany?, sameCompanyConsent? }.</summary>
        Task AcceptAsync(GroupInvitation invitation, bool sameCompany);

        /// <summary>POST /api/site/group-invitations/{id}/refuse → 204.</summary>
        Task RefuseAsync(int invitationId);

        /// <summary>GET /api/site/group-same-company?locale=fr.</summary>
        Task<GroupSameCompany> GetSameCompanyAsync();

        /// <summary>POST /api/site/group-same-company/{id}/confirm { consent }.</summary>
        Task ConfirmSameCompanyAsync(SameCompanyRequest request);

        /// <summary>POST /api/site/group-same-company/{id}/refuse → 204.</summary>
        Task RefuseSameCompanyAsync(int requestId);

        /// <summary>DELETE /api/site/group-same-company → 200 ; 409 SAME_COMPANY_NOT_SET.</summary>
        Task RemoveSameCompanyAsync();
    }

    public class GroupInvitationService : IGroupInvitationService
    {
        private readonly IHttpService _httpService;

        public GroupInvitationService(IHttpService httpService)
        {
            _httpService = httpService;
        }

        public async Task<List<GroupInvitation>> GetInvitationsAsync() =>
            GroupInvitation.ReadList(await _httpService.GetAsync<JObject?>("site/group-invitations?locale=fr"));

        public async Task AcceptAsync(GroupInvitation invitation, bool sameCompany) =>
            await _httpService.PostAsyncWithAuth<JObject?>($"site/group-invitations/{invitation.Id}/accept?locale=fr", invitation.AcceptBody(sameCompany));

        public async Task RefuseAsync(int invitationId) =>
            await _httpService.PostAsyncWithAuth<JObject?>($"site/group-invitations/{invitationId}/refuse", null!);

        public async Task<GroupSameCompany> GetSameCompanyAsync() =>
            GroupSameCompany.Read(await _httpService.GetAsync<JObject?>("site/group-same-company?locale=fr"));

        public async Task ConfirmSameCompanyAsync(SameCompanyRequest request) =>
            await _httpService.PostAsyncWithAuth<JObject?>($"site/group-same-company/{request.Id}/confirm", request.ConfirmBody());

        public async Task RefuseSameCompanyAsync(int requestId) =>
            await _httpService.PostAsyncWithAuth<JObject?>($"site/group-same-company/{requestId}/refuse", null!);

        public async Task RemoveSameCompanyAsync() =>
            await _httpService.DeleAsyncWithAuth<JObject?>("site/group-same-company");
    }
}
