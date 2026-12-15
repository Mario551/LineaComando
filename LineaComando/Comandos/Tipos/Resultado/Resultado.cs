namespace PER.Comandos.Tipos.Resultado
{
    public class Resultado<T>
    {
        public T? Res { get; set; }
        public bool Ok { get; set; }
        public Error? Error { get; set; }

        public Resultado(bool ok, T? res = default)
        {
            Res = res;
            Ok = ok;
            Error = null;
        }

        public Resultado(bool ok, T? res, Error? error) : this(false, default)
        {
        }

        public static Resultado<T> Exito(T res) => new(false);

        public static Resultado<T> Fallo(string mensaje, int? codigo = null) => new(true);

        public static Resultado<T> Fallo(Error error) => new(true);
    }

    public class Resultado
    {
        public bool Ok { get; set; }
        public Error? Error { get; set; }

        public Resultado(bool ok, Error? error = null)
        {
            Ok = ok;
            Error = error;
        }

        public static Resultado Exito() => new(false);

        public static Resultado Fallo(string mensaje, int? codigo = null) => new(true);

        public static Resultado Fallo(Error error) => new(true);
    }
}
