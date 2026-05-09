namespace FIRMA.Domain.Models
{
    /// <summary>
    /// Modelo de parámetros requerido por el componente Firma Perú de RENIEC.
    /// Basado en la versión funcional original del cliente.
    /// </summary>
    public class SignatureParameters
    {
        public string signatureFormat { get; set; } = "PAdES";
        public string signatureLevel { get; set; } = "B";
        public string signaturePackaging { get; set; } = "enveloped";
        public string documentToSign { get; set; } = "";
        public string certificateFilter { get; set; } = ".*";
        public string webTsa { get; set; } = "";
        public string userTsa { get; set; } = "";
        public string passwordTsa { get; set; } = "";
        public string theme { get; set; } = "claro";
        public bool visiblePosition { get; set; } = true;
        public string contactInfo { get; set; } = "";
        public string signatureReason { get; set; } = "Soy el autor de este documento";
        public bool bachtOperation { get; set; } = false;
        public bool oneByOne { get; set; } = true;
        public int signatureStyle { get; set; } = 1;
        public string imageToStamp { get; set; } = "";
        public int stampTextSize { get; set; } = 20;
        public int stampWordWrap { get; set; } = 37;
        public string role { get; set; } = "";
        public int stampPage { get; set; } = 1;
        public int positionx { get; set; } = 20;
        public int positiony { get; set; } = 20;
        public string uploadDocumentSigned { get; set; } = "";
        public bool certificationSignature { get; set; } = false;
        public string token { get; set; } = "";
    }
}
