using System.Runtime.CompilerServices;

// El fixture v0 de las pruebas reutiliza el contexto de inicializacion de Infobip
// (y sus configuraciones internas) para reproducir el esquema anterior a las migraciones.
[assembly: InternalsVisibleTo("DatosTest")]
