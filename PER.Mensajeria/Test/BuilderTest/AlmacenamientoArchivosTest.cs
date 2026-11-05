using Microsoft.Extensions.DependencyInjection;
using PER.Mensajeria.API.Canal;
using PER.Mensajeria.API.Infobip;
using PER.Mensajeria.Aplicacion.Archivos;
using PER.Mensajeria.Builder;

namespace BuilderTest;

public class AlmacenamientoArchivosTest
{
    [Fact]
    public void AgregarWorkerMensajeriaInfobip_DebeRegistrarObtencionArchivoInfobip()
    {
        ServiceCollection servicios = new();
        _ = new MensajeriaBuilder(servicios).AgregarWorkerMensajeriaInfobip(
            new Uri("https://prueba.api.infobip.com"),
            "api-key-prueba");

        using ServiceProvider proveedor = servicios.BuildServiceProvider();
        IObtencionArchivoCanal obtencion = Assert.Single(
            proveedor.GetServices<IObtencionArchivoCanal>());

        Assert.IsType<ObtencionArchivoInfobip>(obtencion);
        Assert.Equal(ObtencionArchivoInfobip.NombreProveedor, obtencion.Proveedor);
    }

    [Fact]
    public void AlmacenamientoArchivos_Registro()
    {
        ServiceCollection sinAlmacenamiento = new();
        _ = new MensajeriaBuilder(sinAlmacenamiento);
        using (ServiceProvider proveedor = sinAlmacenamiento.BuildServiceProvider())
        {
            Assert.Empty(proveedor.GetServices<IAlmacenamientoArchivosMensajeria>());
        }

        string ruta = Path.Combine(
            Path.GetTempPath(),
            $"per_almacenamiento_registro_{Guid.NewGuid():N}");
        ServiceCollection conDisco = new();
        _ = new MensajeriaBuilder(conDisco)
            .AgregarAlmacenamientoArchivosDisco(ruta);
        using (ServiceProvider proveedor = conDisco.BuildServiceProvider())
        {
            IAlmacenamientoArchivosMensajeria almacenamiento =
                Assert.Single(proveedor.GetServices<IAlmacenamientoArchivosMensajeria>());
            Assert.IsType<AlmacenamientoArchivosDisco>(almacenamiento);
            Assert.Equal(AlmacenamientoArchivosDisco.NombreAlmacenamiento, almacenamiento.Nombre);
        }

        MensajeriaBuilder dosAlmacenamientos = new(new ServiceCollection());
        dosAlmacenamientos.AgregarAlmacenamientoArchivosDisco(ruta);

        Assert.Throws<InvalidOperationException>(() =>
            dosAlmacenamientos.AgregarAlmacenamientoArchivosDisco(ruta));
    }

    [Fact]
    public async Task AlmacenamientoDisco_GuardarObtenerEliminar()
    {
        string rutaBase = Path.Combine(
            Path.GetTempPath(),
            $"per_almacenamiento_disco_{Guid.NewGuid():N}");

        try
        {
            AlmacenamientoArchivosDisco almacenamiento = new(
                rutaBase,
                new TimeProviderFijoPrueba(
                    new DateTimeOffset(2026, 11, 5, 10, 0, 0, TimeSpan.Zero)));
            byte[] datos = [10, 20, 30];

            string ubicacion = await almacenamiento.GuardarAsync(
                datos,
                "image/png",
                "../../evil.txt",
                CancellationToken.None);

            Assert.False(Path.IsPathRooted(ubicacion));
            Assert.DoesNotContain("..", ubicacion);
            Assert.StartsWith("2026/11/05/", ubicacion);
            Assert.DoesNotContain("..", Path.GetFileName(ubicacion));

            string rutaGuardada = Path.Combine(
                rutaBase,
                ubicacion.Replace('/', Path.DirectorySeparatorChar));
            Assert.True(File.Exists(rutaGuardada));
            Assert.Equal(datos, await almacenamiento.ObtenerAsync(
                ubicacion,
                CancellationToken.None));

            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                almacenamiento.ObtenerAsync("../fuga.txt", CancellationToken.None));

            await almacenamiento.EliminarAsync(ubicacion, CancellationToken.None);

            Assert.False(File.Exists(rutaGuardada));
            await Assert.ThrowsAsync<FileNotFoundException>(() =>
                almacenamiento.ObtenerAsync(ubicacion, CancellationToken.None));
        }
        finally
        {
            if (Directory.Exists(rutaBase))
            {
                Directory.Delete(rutaBase, recursive: true);
            }
        }
    }

    private sealed class TimeProviderFijoPrueba : TimeProvider
    {
        private readonly DateTimeOffset ahora;

        public TimeProviderFijoPrueba(DateTimeOffset ahora)
        {
            this.ahora = ahora;
        }

        public override DateTimeOffset GetUtcNow()
        {
            return ahora;
        }

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }
}
