namespace DatosTest.Migraciones.V0;

public class NombresBaseDatosMensajeriaV0Test
{
    [Fact]
    public void Postgres_DebeCalificarObjetosConComillasDobles()
    {
        NombresBaseDatosMensajeriaV0 nombres = NombresBaseDatosMensajeriaV0.Postgres("mensajeria");

        Assert.Equal("\"mensajeria\".\"per_mensajes\"", nombres.Mensajes);
        Assert.Equal("\"mensajeria\".\"per_procesamientos_internos_mensaje\"", nombres.ProcesamientosInternosMensaje);
        Assert.Equal("\"mensajeria\".\"per_compactaciones_contexto_conversacion\"", nombres.CompactacionesContextoConversacion);
        Assert.Equal("\"mensajeria\".\"per_ejecuciones_comando_contexto\"", nombres.EjecucionesComandoContexto);
    }

    [Fact]
    public void SqlServer_DebeCalificarObjetosConCorchetes()
    {
        NombresBaseDatosMensajeriaV0 nombres = NombresBaseDatosMensajeriaV0.SqlServer("mensajeria");

        Assert.Equal("[mensajeria].[per_mensajes]", nombres.Mensajes);
        Assert.Equal("[mensajeria].[per_procesamientos_internos_mensaje]", nombres.ProcesamientosInternosMensaje);
        Assert.Equal("[mensajeria].[per_compactaciones_contexto_conversacion]", nombres.CompactacionesContextoConversacion);
        Assert.Equal("[mensajeria].[per_ejecuciones_comando_contexto]", nombres.EjecucionesComandoContexto);
    }

    [Fact]
    public void NormalizarEsquema_DebeRechazarIdentificadorInvalido()
    {
        Assert.Throws<ArgumentException>(() => NombresBaseDatosMensajeriaV0.Postgres("schema-invalido"));
    }
}
