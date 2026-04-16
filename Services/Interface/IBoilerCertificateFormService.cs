namespace RajFabAPI.Services.Interface
{
    public interface IBoilerCertificateFormService
    {
        Task<string> GenerateCertificateFormPdfAsync(string applicationId);
    }
}
