namespace PER.Comandos.LineaComandos.Migraciones.Herramienta;

/// <summary>Texto de ayuda de <c>lineacomando-migrador</c>.</summary>
public static class AyudaMigrador
{
    public static string Texto { get; } =
        """
        lineacomando-migrador: aplica las migraciones de LineaComando con DbUp.

        Uso:
          lineacomando-migrador --proveedor <postgresql|sqlserver> --conexion "<cadena>" --esquema <esquema> [--verificar]
          lineacomando-migrador --help

        Opciones:
          --proveedor <postgresql|sqlserver>  Motor de base de datos (obligatorio, sin distinguir mayúsculas).
          --conexion "<cadena>"               Cadena de conexión a la base de datos (obligatorio).
                                              Nunca se escribe en la salida.
          --esquema <esquema>                 Esquema de LineaComando donde aplicar las migraciones
                                              (obligatorio; letras, dígitos y guiones bajos).
          --verificar                         No aplica ningún script: solo lista las migraciones pendientes.
          -h, --help                          Muestra esta ayuda y termina.

        Códigos de salida:
          0  Migración correcta, o sin migraciones pendientes con --verificar.
          1  La migración falló; se indica el script fallido y el error.
          2  Argumentos inválidos; se indica el error.
          3  Con --verificar, hay migraciones pendientes.

        Ejemplos:
          lineacomando-migrador --proveedor postgresql --conexion "Host=localhost;Database=per;Username=per;Password=***" --esquema lineacomando
          lineacomando-migrador --proveedor postgresql --conexion "Host=localhost;Database=per;Username=per;Password=***" --esquema lineacomando --verificar
        """ + "\n";
}
