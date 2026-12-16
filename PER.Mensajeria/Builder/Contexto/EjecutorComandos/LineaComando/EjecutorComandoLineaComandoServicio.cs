using System.Globalization;
using PER.Comandos.LineaComandos;
using PER.Comandos.LineaComandos.Atributo;
using PER.Comandos.LineaComandos.Cola.Almacen;
using PER.Comandos.LineaComandos.Cola.Colas;
using PER.Comandos.LineaComandos.Cola.Resultados;
using PER.Comandos.Tipos.Resultado;
using PER.Mensajeria.Aplicacion.Contexto;
using PER.Mensajeria.Core.Comandos;

namespace PER.Mensajeria.Builder.Contexto.EjecutorComandos.LineaComando;

public class EjecutorComandoLineaComandoServicio : IEjecutorComandoContextoServicio
{
    private readonly IColaComandosMemoria colaComandosMemoria;
    private readonly IAlmacenColaComandos almacenColaComandos;
    private readonly IResultadosComandos resultadosComandos;
    private readonly IRegistroProcesadoresSerializacionResultadosComando
        registroProcesadoresSerializacionResultadosComando;

    public EjecutorComandoLineaComandoServicio(
        IColaComandosMemoria colaComandosMemoria,
        IAlmacenColaComandos almacenColaComandos,
        IResultadosComandos resultadosComandos,
        IRegistroProcesadoresSerializacionResultadosComando
            registroProcesadoresSerializacionResultadosComando)
    {
        this.colaComandosMemoria = colaComandosMemoria;
        this.almacenColaComandos = almacenColaComandos;
        this.resultadosComandos = resultadosComandos;
        this.registroProcesadoresSerializacionResultadosComando =
            registroProcesadoresSerializacionResultadosComando;
    }

    public string Proveedor => "lineacomando";

    public async Task<ReferenciaEjecucionComandoContexto> EncolarAsync(
        SolicitudEjecutarComandoContexto solicitud,
        CancellationToken cancellationToken)
    {
        if (registroProcesadoresSerializacionResultadosComando
                .ObtenerPorRutaComando(solicitud.Comando.Codigo) is null)
        {
            throw new InvalidOperationException(
                $"El comando '{solicitud.Comando.Codigo}' debe registrar " +
                "IProcesadorResultadoComando mediante Resultado(...).");
        }

        List<Parametro> parametros = new List<Parametro>();
        HashSet<string> nombres = new HashSet<string>(StringComparer.Ordinal);
        string nombreIdentificadorPropietario =
            $"--{ParametrosReservadosComandoContexto.IdentificadorPropietarioContexto}";

        foreach ((string nombre, string valor) in solicitud.Parametros)
        {
            string nombreNormalizado = NormalizarNombreParametro(nombre);
            if (!nombres.Add(nombreNormalizado))
            {
                throw new InvalidOperationException(
                    $"El parámetro '{nombreNormalizado}' fue proporcionado más de una vez.");
            }

            if (string.Equals(
                    nombreNormalizado,
                    nombreIdentificadorPropietario,
                    StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"El parámetro interno '{nombreIdentificadorPropietario}' no puede ser proporcionado por la IA.");
            }

            parametros.Add(new Parametro
            {
                Nombre = nombreNormalizado,
                Valor = valor
            });
        }

        if (!string.IsNullOrWhiteSpace(solicitud.Solicitud.TelefonoOrigen))
        {
            parametros.Add(new Parametro
            {
                Nombre = nombreIdentificadorPropietario,
                Valor = solicitud.Solicitud.TelefonoOrigen
            });
        }

        string argumentos = ArgumentosLineaComando.Serializar(parametros);

        ComandoEncolado comando = await colaComandosMemoria.EncolarAsync(
            new SolicitudComando
            {
                RutaComando = solicitud.Comando.Codigo,
                Argumentos = argumentos,
                DatosDeComando = null
            },
            cancellationToken);

        return new ReferenciaEjecucionComandoContexto
        {
            Proveedor = Proveedor,
            IdentificadorExterno = comando.ComandoId.ToString(CultureInfo.InvariantCulture)
        };
    }

    private static string NormalizarNombreParametro(string nombre)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(nombre);

        return nombre.StartsWith("--", StringComparison.Ordinal)
            ? nombre
            : $"--{nombre}";
    }

    public async Task<ConsultaEjecucionComandoContexto> ConsultarAsync(
        ReferenciaEjecucionComandoContexto referencia,
        CancellationToken cancellationToken)
    {
        long comandoId = ObtenerComandoId(referencia);
        ResultadoComandoPersistido? resultado = await almacenColaComandos.ObtenerResultadoPersistidoAsync(
            comandoId,
            cancellationToken);
        if (resultado is null)
        {
            return new ConsultaEjecucionComandoContexto
            {
                Estado = EstadoEjecucionComandoExternaContextoTipo.Inexistente,
                Error = $"El comando externo {comandoId} no existe."
            };
        }

        return new ConsultaEjecucionComandoContexto
        {
            Estado = resultado.Estado switch
            {
                "pendiente" => EstadoEjecucionComandoExternaContextoTipo.Pendiente,
                "procesando" => EstadoEjecucionComandoExternaContextoTipo.Procesando,
                "completado" => EstadoEjecucionComandoExternaContextoTipo.Completado,
                "fallido" => EstadoEjecucionComandoExternaContextoTipo.Fallido,
                _ => throw new InvalidOperationException(
                    $"El estado externo '{resultado.Estado}' del comando {comandoId} no es valido.")
            },
            Error = resultado.MensajeError
        };
    }

    public async Task<Resultado<IResultadoComandoContexto>> EsperarResultadoAsync(
        ReferenciaEjecucionComandoContexto referencia,
        CancellationToken cancellationToken)
    {
        long comandoId = ObtenerComandoId(referencia);
        ResultadoComandoPersistido? persistido = await almacenColaComandos.ObtenerResultadoPersistidoAsync(
            comandoId,
            cancellationToken);
        if (persistido is null)
        {
            return Resultado<IResultadoComandoContexto>.Fallo($"El comando externo {comandoId} no existe.");
        }

        if (persistido.Estado == "completado" && persistido.PayloadResultado is null)
        {
            return Resultado<IResultadoComandoContexto>.Fallo(
                $"El comando {comandoId} esta completado, pero no tiene payload durable recuperable.");
        }

        ResultadoComando? resultado;
        if (persistido.Estado is "completado" or "fallido")
        {
            resultado = await resultadosComandos.ObtenerResultadoAsync(comandoId, cancellationToken);
        }
        else
        {
            ComandoEncolado comando = await colaComandosMemoria.EsperarComandoAsync(comandoId, cancellationToken);
            resultado = await comando.Resultado.WaitAsync(cancellationToken);
        }

        if (resultado is null)
        {
            return Resultado<IResultadoComandoContexto>.Fallo(
                $"No fue posible recuperar el resultado durable del comando {comandoId}.");
        }

        if (!resultado.Exitoso)
        {
            return Resultado<IResultadoComandoContexto>.Fallo(
                resultado.MensajeError ?? $"El comando {comandoId} fallo sin detalle.");
        }

        return resultado.Salida switch
        {
            null => Resultado<IResultadoComandoContexto>.Fallo(
                $"El comando {comandoId} finalizó sin salida recuperable."),
            string salidaTexto => Resultado<IResultadoComandoContexto>.Exito(new ResultadoTextoComando(salidaTexto)),
            IResultadoComandoContexto resultadoTipado => Resultado<IResultadoComandoContexto>.Exito(resultadoTipado),
            _ => Resultado<IResultadoComandoContexto>.Fallo(
                $"La salida de tipo '{resultado.Salida.GetType().Name}' no implementa IResultadoComandoContexto.")
        };
    }

    public async Task AbandonarAsync(
        ReferenciaEjecucionComandoContexto referencia,
        string motivo,
        CancellationToken cancellationToken)
    {
        long comandoId = ObtenerComandoId(referencia);
        ResultadoComandoPersistido? resultado = await almacenColaComandos.ObtenerResultadoPersistidoAsync(
            comandoId,
            cancellationToken);
        if (resultado is null || resultado.Estado is "completado" or "fallido")
        {
            return;
        }

        await almacenColaComandos.MarcarComoProcesadoAsync(
            comandoId,
            ResultadoComando.Fallo(motivo),
            cancellationToken);
    }

    private long ObtenerComandoId(ReferenciaEjecucionComandoContexto referencia)
    {
        if (!string.Equals(referencia.Proveedor, Proveedor, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"La referencia pertenece al proveedor '{referencia.Proveedor}' y no a '{Proveedor}'.");
        }

        if (!long.TryParse(
                referencia.IdentificadorExterno,
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out long comandoId)
            || comandoId <= 0)
        {
            throw new InvalidOperationException(
                $"El identificador externo '{referencia.IdentificadorExterno}' no es un ComandoId valido.");
        }

        return comandoId;
    }
}
