using FIRMA.Domain.Models;

namespace FIRMA.Domain.Interfaces
{
    public interface IFirmaService
    {
        Task<string> GetFirmaPeruTokenAsync();
        SignatureParameters GetParameters(string name, string token, string? projectId = null);
        Task<bool> SaveSignedDocumentAsync(string id, Stream fileStream, string? projectId = null);
        string GetDownloadUrl(string fileName, string? projectId = null);
    }
}
