using System.Net.Http.Headers;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using PER.Mensajeria.Aplicacion.Contexto;
using PER.Mensajeria.Aplicacion.Contexto.IntencionOpenCode;
using PER.Mensajeria.Aplicacion.Contexto.Renderizado;
using PER.Mensajeria.Aplicacion.Contexto.Salida;
using PER.Mensajeria.Aplicacion.Contexto.Salida.Estrategias;
using PER.Mensajeria.Builder.Contexto.EjecutorComandos.LineaComando;

namespace PER.Mensajeria.Builder;

public class ContextoMensajeriaBuilder : IContextoMensajeriaBuilder
{
    private readonly IServiceCollection servicios;

    public ContextoMensajeriaBuilder(IServiceCollection servicios)
    {
        this.servicios = servicios;
        RegistrarLecturaMensajesSalientes();
    }

    public IContextoMensajeriaBuilder AgregarFiltro<TFiltro>()
        where TFiltro : class, IFiltroContextoConversacion
    {
        servicios.AddTransient<IFiltroContextoConversacion, TFiltro>();
        return this;
    }

    public IContextoMensajeriaBuilder AgregarEstrategiaRenderizado<TEstrategia>()
        where TEstrategia : class, IEstrategiaRenderizadoMensajeContexto
    {
        servicios.AddScoped<IEstrategiaRenderizadoMensajeContexto, TEstrategia>();
        return this;
    }

    public IContextoMensajeriaBuilder AgregarEstrategiaLecturaSalida<TEstrategia>()
        where TEstrategia : class, IEstrategiaLecturaMensajeSaliente
    {
        Type implementacion = typeof(TEstrategia);
        bool registrada = servicios.Any(descriptor =>
            descriptor.ServiceType == typeof(IEstrategiaLecturaMensajeSaliente)
            && descriptor.ImplementationType == implementacion);
        if (!registrada)
        {
            servicios.AddScoped<IEstrategiaLecturaMensajeSaliente, TEstrategia>();
        }

        return this;
    }

    public IContextoMensajeriaBuilder UsarIntencion<TIntencion>()
        where TIntencion : class, IIntencionContextoConversacionServicio
    {
        ReemplazarTransient<IIntencionContextoConversacionServicio, TIntencion>();
        return this;
    }

    public IContextoMensajeriaBuilder UsarIntencionOpenRouter(
        string apiKey,
        Action<IOpenRouterMensajeriaBuilder> configurar)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(apiKey);
        ArgumentNullException.ThrowIfNull(configurar);

        OpenRouterMensajeriaBuilder openRouterBuilder = new(servicios, apiKey);
        configurar(openRouterBuilder);
        if (!openRouterBuilder.ModeloConfigurado)
        {
            throw new InvalidOperationException("OpenRouter debe configurar un adapter de modelo.");
        }

        return this;
    }

    public IContextoMensajeriaBuilder UsarIntencionOpenCode(
        string promptAgente,
        string nombreAgente,
        Action<ConfiguracionIntencionOpenCode> configurar)
    {
        ArgumentNullException.ThrowIfNull(configurar);

        ConfiguracionIntencionOpenCode configuracion =
            new(promptAgente, nombreAgente);
        configurar(configuracion);
        ValidarConfiguracionOpenCode(configuracion);

        RemoverServicios<ConfiguracionIntencionOpenCode>();
        RemoverServicios<ICapacidadesModeloIA>();
        RemoverServicios<IOpenCodeAgenteAdaptador>();
        RemoverServicios<IIntencionContextoConversacionServicio>();
        RemoverServicios<IOpenCodeCliente>();

        if (!servicios.Any(descriptor =>
            descriptor.ServiceType == typeof(ICacheVentanaAgenteOpenCode)))
        {
            servicios.AddSingleton<
                ICacheVentanaAgenteOpenCode,
                CacheVentanaAgenteOpenCode>();
        }

        servicios.AddSingleton(configuracion);
        servicios.AddSingleton<ICapacidadesModeloIA>(configuracion.Capacidades);
        servicios.AddTransient<
            IOpenCodeAgenteAdaptador,
            OpenCodeAgenteAdaptador>();
        servicios.AddTransient<
            IIntencionContextoConversacionServicio,
            OpenCodeIntencionContextoServicio>();
        servicios
            .AddHttpClient<IOpenCodeCliente, OpenCodeCliente>(cliente =>
            {
                cliente.BaseAddress = NormalizarServidor(
                    configuracion.Servidor!);
                cliente.Timeout = configuracion.Timeout;

                string credenciales = Convert.ToBase64String(
                    Encoding.UTF8.GetBytes(
                        $"{configuracion.AutenticacionBasica!.Usuario}:"
                        + configuracion.AutenticacionBasica.Contrasena));
                cliente.DefaultRequestHeaders.Authorization =
                    new AuthenticationHeaderValue(
                        "Basic",
                        credenciales);
            })
            .RedactLoggedHeaders(["Authorization"]);

        return this;
    }

    public IContextoMensajeriaBuilder UsarCatalogoComandos<TCatalogo>()
        where TCatalogo : class, IProveedorCatalogoComandoContextoServicio
    {
        ReemplazarTransient<IProveedorCatalogoComandoContextoServicio, TCatalogo>();
        return this;
    }

    public IContextoMensajeriaBuilder UsarEjecutorComandos<TEjecutor>()
        where TEjecutor : class, IEjecutorComandoContextoServicio
    {
        ReemplazarTransient<IEjecutorComandoContextoServicio, TEjecutor>();
        return this;
    }

    public IContextoMensajeriaBuilder UsarEjecutorLineaComando()
    {
        ReemplazarTransient<IEjecutorComandoContextoServicio, EjecutorComandoLineaComandoServicio>();
        return this;
    }

    private void RegistrarLecturaMensajesSalientes()
    {
        AgregarEstrategiaLecturaSalida<EstrategiaLecturaTextoMensajeSaliente>();
        AgregarEstrategiaLecturaSalida<EstrategiaLecturaUbicacionMensajeSaliente>();
        AgregarEstrategiaLecturaSalida<EstrategiaLecturaBotonesMensajeSaliente>();
        AgregarEstrategiaLecturaSalida<EstrategiaLecturaListaMensajeSaliente>();
        AgregarEstrategiaLecturaSalida<EstrategiaLecturaContactoMensajeSaliente>();

        if (!servicios.Any(descriptor =>
            descriptor.ServiceType == typeof(ILectorMensajesSalientes)))
        {
            servicios.AddScoped<ILectorMensajesSalientes, LectorMensajesSalientes>();
        }

        if (!servicios.Any(descriptor =>
            descriptor.ServiceType == typeof(ConfiguracionTiposMensajeSalida)))
        {
            servicios.AddSingleton(new ConfiguracionTiposMensajeSalida());
        }
    }

    private void ReemplazarTransient<TServicio, TImplementacion>()
        where TServicio : class
        where TImplementacion : class, TServicio
    {
        RemoverServicios<TServicio>();
        servicios.AddTransient<TServicio, TImplementacion>();
    }

    private void RemoverServicios<TServicio>()
    {
        Type tipoServicio = typeof(TServicio);

        for (int indice = servicios.Count - 1; indice >= 0; indice--)
        {
            if (servicios[indice].ServiceType == tipoServicio)
            {
                servicios.RemoveAt(indice);
            }
        }
    }

    private static void ValidarConfiguracionOpenCode(
        ConfiguracionIntencionOpenCode configuracion)
    {
        configuracion.ValidarLimitesVentana();

        if (configuracion.Servidor is null
            || !configuracion.Servidor.IsAbsoluteUri
            || configuracion.Servidor.Scheme
                is not ("http" or "https"))
        {
            throw new InvalidOperationException(
                "OpenCode requiere un servidor HTTP o HTTPS absoluto.");
        }

        if (!string.IsNullOrEmpty(configuracion.Servidor.UserInfo))
        {
            throw new InvalidOperationException(
                "El servidor OpenCode no debe incluir credenciales embebidas en la URL; use AutenticacionBasica.");
        }

        if (configuracion.AutenticacionBasica is null)
        {
            throw new InvalidOperationException(
                "OpenCode requiere configuracion de autenticacion basica.");
        }

        if (configuracion.Timeout <= TimeSpan.Zero)
        {
            throw new InvalidOperationException(
                "El timeout de OpenCode debe ser mayor que cero.");
        }
    }

    private static Uri NormalizarServidor(Uri servidor)
    {
        string valor = servidor.AbsoluteUri.EndsWith(
            "/",
            StringComparison.Ordinal)
            ? servidor.AbsoluteUri
            : servidor.AbsoluteUri + "/";
        return new Uri(valor);
    }
}
