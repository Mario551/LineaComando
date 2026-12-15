using PER.Comandos.Tipos.Resultado;

namespace ComandosTest;

public class ResultadoTiposTest
{
    [Fact]
    public void ResultadoGenerico_Exito_DebeEstablecerOkResYErrorNulo()
    {
        Resultado<string> resultado = Resultado<string>.Exito("payload-ok");

        Assert.True(resultado.Ok);
        Assert.Equal("payload-ok", resultado.Res);
        Assert.Null(resultado.Error);
    }

    [Fact]
    public void ResultadoGenerico_FalloConMensajeYCodigo_DebeEstablecerError()
    {
        Resultado<string> conCodigo = Resultado<string>.Fallo("Proveedor inválido", 422);

        Assert.False(conCodigo.Ok);
        Assert.Null(conCodigo.Res);
        Assert.NotNull(conCodigo.Error);
        Assert.Equal("Proveedor inválido", conCodigo.Error.Mensaje);
        Assert.Equal(422, conCodigo.Error.Codigo);

        Resultado<string> sinCodigo = Resultado<string>.Fallo("Proveedor inválido");

        Assert.False(sinCodigo.Ok);
        Assert.Null(sinCodigo.Res);
        Assert.NotNull(sinCodigo.Error);
        Assert.Equal("Proveedor inválido", sinCodigo.Error.Mensaje);
        Assert.Null(sinCodigo.Error.Codigo);
    }

    [Fact]
    public void ResultadoGenerico_FalloConObjetoError_DebeConservarError()
    {
        Error error = new("Error explícito", 500);

        Resultado<string> resultado = Resultado<string>.Fallo(error);

        Assert.False(resultado.Ok);
        Assert.Null(resultado.Res);
        Assert.NotNull(resultado.Error);
        Assert.Same(error, resultado.Error);
        Assert.Equal("Error explícito", resultado.Error.Mensaje);
        Assert.Equal(500, resultado.Error.Codigo);
    }

    [Fact]
    public void ResultadoGenerico_FalloConErrorNulo_DebeLanzarArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => Resultado<string>.Fallo((Error)null!));
    }

    [Fact]
    public void ResultadoGenerico_ConstructorTresParametros_DebeAsignarOkResYError()
    {
        Error error = new("fallo ctor", 400);

        Resultado<string> fallo = new(false, null, error);

        Assert.False(fallo.Ok);
        Assert.Null(fallo.Res);
        Assert.NotNull(fallo.Error);
        Assert.Same(error, fallo.Error);
        Assert.Equal("fallo ctor", fallo.Error.Mensaje);
        Assert.Equal(400, fallo.Error.Codigo);

        Resultado<string> exito = new(true, "ok", null);

        Assert.True(exito.Ok);
        Assert.Equal("ok", exito.Res);
        Assert.Null(exito.Error);
    }

    [Fact]
    public void ResultadoSinTipo_Exito_DebeEstablecerOkYErrorNulo()
    {
        Resultado resultado = Resultado.Exito();

        Assert.True(resultado.Ok);
        Assert.Null(resultado.Error);
    }

    [Fact]
    public void ResultadoSinTipo_FalloConMensajeYCodigo_DebeEstablecerError()
    {
        Resultado conCodigo = Resultado.Fallo("Proveedor inválido", 422);

        Assert.False(conCodigo.Ok);
        Assert.NotNull(conCodigo.Error);
        Assert.Equal("Proveedor inválido", conCodigo.Error.Mensaje);
        Assert.Equal(422, conCodigo.Error.Codigo);

        Resultado sinCodigo = Resultado.Fallo("Proveedor inválido");

        Assert.False(sinCodigo.Ok);
        Assert.NotNull(sinCodigo.Error);
        Assert.Equal("Proveedor inválido", sinCodigo.Error.Mensaje);
        Assert.Null(sinCodigo.Error.Codigo);
    }

    [Fact]
    public void ResultadoSinTipo_FalloConObjetoError_DebeConservarError()
    {
        Error error = new("Error explícito", 500);

        Resultado resultado = Resultado.Fallo(error);

        Assert.False(resultado.Ok);
        Assert.NotNull(resultado.Error);
        Assert.Same(error, resultado.Error);
        Assert.Equal("Error explícito", resultado.Error.Mensaje);
        Assert.Equal(500, resultado.Error.Codigo);
    }

    [Fact]
    public void ResultadoSinTipo_FalloConErrorNulo_DebeLanzarArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => Resultado.Fallo((Error)null!));
    }

    [Fact]
    public void ConstructoresHeredados_DebenMantenerCompatibilidad()
    {
        Resultado<string> generico = new(true, "legacy");

        Assert.True(generico.Ok);
        Assert.Equal("legacy", generico.Res);
        Assert.Null(generico.Error);

        Resultado sinTipo = new(false, new Error("x"));

        Assert.False(sinTipo.Ok);
        Assert.NotNull(sinTipo.Error);
        Assert.Equal("x", sinTipo.Error.Mensaje);
        Assert.Null(sinTipo.Error.Codigo);
    }
}
