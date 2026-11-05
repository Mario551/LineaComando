using PER.Mensajeria.Core.Constante;
using PER.Mensajeria.Core.Multimedia;

namespace CoreTest.Multimedia;

public class TipoContenidoMultimediaTest
{
    [Theory]
    [InlineData("image/jpeg")]
    [InlineData("image/png")]
    [InlineData("video/mp4")]
    [InlineData("video/3gpp")]
    [InlineData("application/pdf")]
    [InlineData("application/vnd.openxmlformats-officedocument.wordprocessingml.document")]
    [InlineData("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet")]
    [InlineData("application/vnd.openxmlformats-officedocument.presentationml.presentation")]
    [InlineData("text/plain")]
    public void TipoContenidoMultimedia_DesdeMime(string mime)
    {
        TipoContenidoMultimedia esperado = Assert.Single(
            TipoContenidoMultimedia.Todos,
            tipo => string.Equals(tipo.Mime, mime, StringComparison.OrdinalIgnoreCase));

        Assert.Same(esperado, TipoContenidoMultimedia.DesdeMime(mime));
    }

    [Fact]
    public void TipoContenidoMultimedia_DesdeMimeDesconocido_DebeLanzar()
    {
        Assert.Throws<ArgumentException>(() => TipoContenidoMultimedia.DesdeMime("image/gif"));
    }

    [Fact]
    public void TipoContenidoMultimedia_TryDesdeMimeDesconocido_DebeDevolverFalse()
    {
        Assert.False(TipoContenidoMultimedia.TryDesdeMime("image/gif", out TipoContenidoMultimedia? tipo));
        Assert.Null(tipo);
    }

    [Theory]
    [InlineData("image/jpeg", TipoMensajeConstante.Imagen, "jpeg")]
    [InlineData("image/png", TipoMensajeConstante.Imagen, "png")]
    [InlineData("video/mp4", TipoMensajeConstante.Video, "mp4")]
    [InlineData("video/3gpp", TipoMensajeConstante.Video, "3gp")]
    [InlineData("application/pdf", TipoMensajeConstante.Documento, "pdf")]
    [InlineData("application/vnd.openxmlformats-officedocument.wordprocessingml.document", TipoMensajeConstante.Documento, "docx")]
    [InlineData("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", TipoMensajeConstante.Documento, "xlsx")]
    [InlineData("application/vnd.openxmlformats-officedocument.presentationml.presentation", TipoMensajeConstante.Documento, "pptx")]
    [InlineData("text/plain", TipoMensajeConstante.Documento, "txt")]
    public void TipoContenidoMultimedia_TipoMensajeYExtension(
        string mime,
        string tipoMensajeEsperado,
        string extensionEsperada)
    {
        TipoContenidoMultimedia tipo = TipoContenidoMultimedia.DesdeMime(mime);

        Assert.Equal(tipoMensajeEsperado, tipo.TipoMensaje);
        Assert.Equal(extensionEsperada, tipo.Extension);
    }
}
