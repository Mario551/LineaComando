namespace PER.Comandos.Tipos.Resultado
{
    public class Resultado<T>
    {
        public T? Res { get; set; }
        public bool Ok { get; set; }
        public Error? Error { get; set; }

        private Resultado(bool ok, T? res = default)
        {
            Res = res;
            Ok = ok;
            Error = null;
        }

        private Resultado(bool ok, T? res, Error? error)
        {
            Res = res;
            Ok = ok;
            Error = error;
        }

        public static Resultado<T> Exito(T res) => new(true, res);

        public static Resultado<T> Fallo(string mensaje, int? codigo = null) =>
            new(false, default, new Error(mensaje, codigo));

        public static Resultado<T> Fallo(Error error)
        {
            ArgumentNullException.ThrowIfNull(error);
            return new(false, default, error);
        }
    }

    public class Resultado
    {
        public bool Ok { get; set; }
        public Error? Error { get; set; }

        private Resultado(bool ok, Error? error = null)
        {
            Ok = ok;
            Error = error;
        }

        public static Resultado Exito() => new(true);

        public static Resultado Fallo(string mensaje, int? codigo = null) =>
            new(false, new Error(mensaje, codigo));

        public static Resultado Fallo(Error error)
        {
            ArgumentNullException.ThrowIfNull(error);
            return new(false, error);
        }
    }
}
