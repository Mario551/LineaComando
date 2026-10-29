using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using PER.Mensajeria.Datos.Migraciones;

namespace DatosTest;

public class NotificacionAdministradorModeloTest
{
    [Fact]
    public void Modelo_NotificacionesAdministrador_DebeTenerTablasYRestricciones()
    {
        using ContextoMigracionMensajeriaPostgreSql contexto = CrearContexto();
        IRelationalModel modelo = contexto.GetService<IDesignTimeModel>()
            .Model
            .GetRelationalModel();

        Assert.Contains(modelo.Tables, tabla => tabla.Name == "per_tipos_notificacion_administrador");
        Assert.Contains(modelo.Tables, tabla => tabla.Name == "per_estados_notificacion_administrador");
        Assert.Contains(modelo.Tables, tabla => tabla.Name == "per_notificaciones_administrador");
        Assert.Contains(modelo.Tables, tabla => tabla.Name == "per_datos_notificacion_administrador");

        ITable notificaciones = modelo.Tables.Single(
            tabla => tabla.Name == "per_notificaciones_administrador");
        ITable datos = modelo.Tables.Single(
            tabla => tabla.Name == "per_datos_notificacion_administrador");

        Assert.Equal(
            [
                ("fk_notificaciones_administrador_conversacion", "per_conversaciones", ReferentialAction.Restrict),
                ("fk_notificaciones_administrador_estado", "per_estados_notificacion_administrador", ReferentialAction.Restrict),
                ("fk_notificaciones_administrador_mensaje", "per_mensajes", ReferentialAction.Restrict),
                ("fk_notificaciones_administrador_tipo", "per_tipos_notificacion_administrador", ReferentialAction.Restrict)
            ],
            notificaciones.ForeignKeyConstraints
                .OrderBy(llave => llave.Name)
                .Select(llave => (llave.Name, llave.PrincipalTable.Name, llave.OnDeleteAction)));

        IForeignKeyConstraint claveDatos = Assert.Single(datos.ForeignKeyConstraints);
        Assert.Equal("fk_datos_notificacion_administrador_notificacion", claveDatos.Name);
        Assert.Equal("per_notificaciones_administrador", claveDatos.PrincipalTable.Name);
        Assert.Equal(ReferentialAction.Cascade, claveDatos.OnDeleteAction);

        ITableIndex indiceEstado = Assert.Single(
            notificaciones.Indexes,
            indice => indice.Name == "ix_notificaciones_administrador_estado_fecha");
        Assert.False(indiceEstado.IsUnique);
        Assert.Equal(
            ["id_estado_notificacion_administrador", "fecha_creacion"],
            indiceEstado.Columns.Select(columna => columna.Name));

        ITableIndex indiceUnico = Assert.Single(
            datos.Indexes,
            indice => indice.Name == "ux_datos_notificacion_administrador_clave");
        Assert.True(indiceUnico.IsUnique);
        Assert.Equal(
            ["id_notificacion_administrador", "clave"],
            indiceUnico.Columns.Select(columna => columna.Name));
    }

    private static ContextoMigracionMensajeriaPostgreSql CrearContexto()
    {
        DbContextOptionsBuilder<ContextoMigracionMensajeriaPostgreSql> builder = new();
        OpcionesContextoMigracion.Configurar(
            builder,
            MotorBaseDatosMigracion.PostgreSql,
            "Host=localhost;Database=per_mensajeria_migraciones",
            null,
            OpcionesContextoMigracion.TablaHistorialMensajeria);
        return new ContextoMigracionMensajeriaPostgreSql(builder.Options, null);
    }
}
