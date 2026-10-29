using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace PER.Mensajeria.Datos.Migraciones.PostgreSql
{
    /// <inheritdoc />
    public partial class _0000_Inicial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "per_canales_comunicacion",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:IdentitySequenceOptions", "'4', '1', '', '', 'False', '1'")
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    canal = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    descripcion = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_per_canales_comunicacion", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "per_direcciones_mensaje",
                columns: table => new
                {
                    id = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    descripcion = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_per_direcciones_mensaje", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "per_estados_ejecucion_comando_contexto",
                columns: table => new
                {
                    id = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    descripcion = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_per_estados_ejecucion_comando_contexto", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "per_estados_envio_mensaje",
                columns: table => new
                {
                    id = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    descripcion = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_per_estados_envio_mensaje", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "per_estados_procesamiento_interno_mensaje",
                columns: table => new
                {
                    id = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    descripcion = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_per_estados_procesamiento_interno_mensaje", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "per_roles_contexto_ia",
                columns: table => new
                {
                    id = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    descripcion = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_per_roles_contexto_ia", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "per_tipos_contenido_archivo",
                columns: table => new
                {
                    id = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    descripcion = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_per_tipos_contenido_archivo", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "per_tipos_entrada_contexto_ia",
                columns: table => new
                {
                    id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    descripcion = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_per_tipos_entrada_contexto_ia", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "per_tipos_mensaje",
                columns: table => new
                {
                    id = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    descripcion = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_per_tipos_mensaje", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "per_tipos_participante_conversacion",
                columns: table => new
                {
                    id = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    descripcion = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_per_tipos_participante_conversacion", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "per_tipos_procesamiento_interno_mensaje",
                columns: table => new
                {
                    id = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    descripcion = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_per_tipos_procesamiento_interno_mensaje", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "per_cuentas_canal",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    id_canal_comunicacion = table.Column<int>(type: "integer", nullable: false),
                    cuenta = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    descripcion = table.Column<string>(type: "text", nullable: false),
                    activa = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_per_cuentas_canal", x => x.id);
                    table.ForeignKey(
                        name: "fk_cuentas_canal_canal_comunicacion",
                        column: x => x.id_canal_comunicacion,
                        principalTable: "per_canales_comunicacion",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "per_participantes_conversacion",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    id_tipo_participante_conversacion = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    identificador_participante = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_per_participantes_conversacion", x => x.id);
                    table.ForeignKey(
                        name: "fk_participantes_conversacion_tipo",
                        column: x => x.id_tipo_participante_conversacion,
                        principalTable: "per_tipos_participante_conversacion",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "per_conversaciones",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    id_cuenta_canal = table.Column<long>(type: "bigint", nullable: false),
                    fecha_creacion = table.Column<DateTime>(type: "timestamp without time zone", nullable: false, defaultValueSql: "LOCALTIMESTAMP"),
                    fecha_actualizacion = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_per_conversaciones", x => x.id);
                    table.ForeignKey(
                        name: "fk_conversaciones_cuenta_canal",
                        column: x => x.id_cuenta_canal,
                        principalTable: "per_cuentas_canal",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "per_conversaciones_participantes",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    id_conversacion = table.Column<long>(type: "bigint", nullable: false),
                    id_participante_conversacion = table.Column<long>(type: "bigint", nullable: false),
                    fecha_union = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    fecha_salida = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    activo = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_per_conversaciones_participantes", x => x.id);
                    table.ForeignKey(
                        name: "fk_conversaciones_participantes_conversacion",
                        column: x => x.id_conversacion,
                        principalTable: "per_conversaciones",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_conversaciones_participantes_participante",
                        column: x => x.id_participante_conversacion,
                        principalTable: "per_participantes_conversacion",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "per_archivos_mensaje",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    id_mensaje = table.Column<long>(type: "bigint", nullable: false),
                    id_tipo_contenido_archivo = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    nombre_archivo = table.Column<string>(type: "text", nullable: true),
                    tamano_bytes = table.Column<long>(type: "bigint", nullable: true),
                    ubicacion_archivo = table.Column<string>(type: "text", nullable: false),
                    proveedor_almacenamiento = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    identificador_externo_archivo = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    fecha_creacion = table.Column<DateTime>(type: "timestamp without time zone", nullable: false, defaultValueSql: "LOCALTIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_per_archivos_mensaje", x => x.id);
                    table.ForeignKey(
                        name: "fk_archivos_mensaje_tipo_contenido",
                        column: x => x.id_tipo_contenido_archivo,
                        principalTable: "per_tipos_contenido_archivo",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "per_compactaciones_contexto_conversacion",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    id_conversacion = table.Column<long>(type: "bigint", nullable: false),
                    id_linea_conversacion_origen = table.Column<long>(type: "bigint", nullable: false),
                    id_compactacion_contexto_anterior = table.Column<long>(type: "bigint", nullable: true),
                    id_informacion_tecnica_llamada_ia = table.Column<long>(type: "bigint", nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false),
                    contenido = table.Column<string>(type: "text", nullable: false),
                    fecha_creacion = table.Column<DateTime>(type: "timestamp without time zone", nullable: false, defaultValueSql: "LOCALTIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_per_compactaciones_contexto_conversacion", x => x.id);
                    table.ForeignKey(
                        name: "fk_compactaciones_contexto_anterior",
                        column: x => x.id_compactacion_contexto_anterior,
                        principalTable: "per_compactaciones_contexto_conversacion",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_compactaciones_contexto_conversacion",
                        column: x => x.id_conversacion,
                        principalTable: "per_conversaciones",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "per_lineas_conversacion",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    id_conversacion = table.Column<long>(type: "bigint", nullable: false),
                    id_compactacion_contexto_inicial = table.Column<long>(type: "bigint", nullable: true),
                    fecha_inicio = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    fecha_ultima_actividad = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    activa = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_per_lineas_conversacion", x => x.id);
                    table.ForeignKey(
                        name: "fk_lineas_conversacion_compactacion_contexto_inicial",
                        column: x => x.id_compactacion_contexto_inicial,
                        principalTable: "per_compactaciones_contexto_conversacion",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_lineas_conversacion_conversacion",
                        column: x => x.id_conversacion,
                        principalTable: "per_conversaciones",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "per_mensajes",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    id_linea_conversacion = table.Column<long>(type: "bigint", nullable: false),
                    id_tipo_mensaje = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    id_direccion_mensaje = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    telefono_origen = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    telefono_destino = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    contenido = table.Column<string>(type: "text", nullable: true),
                    identificador_externo_mensaje = table.Column<string>(type: "text", nullable: true),
                    fecha_mensaje = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    fecha_creacion = table.Column<DateTime>(type: "timestamp without time zone", nullable: false, defaultValueSql: "LOCALTIMESTAMP"),
                    fecha_actualizacion = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_per_mensajes", x => x.id);
                    table.ForeignKey(
                        name: "fk_mensajes_direccion_mensaje",
                        column: x => x.id_direccion_mensaje,
                        principalTable: "per_direcciones_mensaje",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_mensajes_linea_conversacion",
                        column: x => x.id_linea_conversacion,
                        principalTable: "per_lineas_conversacion",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_mensajes_tipo_mensaje",
                        column: x => x.id_tipo_mensaje,
                        principalTable: "per_tipos_mensaje",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "per_envios_mensaje",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    id_mensaje = table.Column<long>(type: "bigint", nullable: false),
                    id_estado_envio_mensaje = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    intentos = table.Column<int>(type: "integer", nullable: false),
                    error = table.Column<string>(type: "text", nullable: true),
                    fecha_creacion = table.Column<DateTime>(type: "timestamp without time zone", nullable: false, defaultValueSql: "LOCALTIMESTAMP"),
                    fecha_ultimo_intento = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    fecha_enviado = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_per_envios_mensaje", x => x.id);
                    table.ForeignKey(
                        name: "fk_envios_mensaje_estado",
                        column: x => x.id_estado_envio_mensaje,
                        principalTable: "per_estados_envio_mensaje",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_envios_mensaje_mensaje",
                        column: x => x.id_mensaje,
                        principalTable: "per_mensajes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "per_procesamientos_internos_mensaje",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    id_mensaje = table.Column<long>(type: "bigint", nullable: false),
                    id_tipo_procesamiento_interno_mensaje = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    id_estado_procesamiento_interno_mensaje = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    intentos = table.Column<int>(type: "integer", nullable: false),
                    error = table.Column<string>(type: "text", nullable: true),
                    fecha_creacion = table.Column<DateTime>(type: "timestamp without time zone", nullable: false, defaultValueSql: "LOCALTIMESTAMP"),
                    fecha_procesado = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_per_procesamientos_internos_mensaje", x => x.id);
                    table.ForeignKey(
                        name: "fk_procesamientos_internos_mensaje_estado",
                        column: x => x.id_estado_procesamiento_interno_mensaje,
                        principalTable: "per_estados_procesamiento_interno_mensaje",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_procesamientos_internos_mensaje_mensaje",
                        column: x => x.id_mensaje,
                        principalTable: "per_mensajes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_procesamientos_internos_mensaje_tipo",
                        column: x => x.id_tipo_procesamiento_interno_mensaje,
                        principalTable: "per_tipos_procesamiento_interno_mensaje",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "per_informacion_tecnica_llamadas_ia_linea_conversacion",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    id_linea_conversacion = table.Column<long>(type: "bigint", nullable: false),
                    id_procesamiento_interno_mensaje = table.Column<long>(type: "bigint", nullable: false),
                    id_mensaje = table.Column<long>(type: "bigint", nullable: true),
                    proveedor = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    modelo = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    adaptador = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    iteracion = table.Column<int>(type: "integer", nullable: false),
                    accion_decidida = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    finish_reason = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    native_finish_reason = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    prompt_tokens = table.Column<int>(type: "integer", nullable: true),
                    completion_tokens = table.Column<int>(type: "integer", nullable: true),
                    reasoning_tokens = table.Column<int>(type: "integer", nullable: true),
                    total_tokens = table.Column<int>(type: "integer", nullable: true),
                    request_json = table.Column<string>(type: "text", nullable: true),
                    response_json = table.Column<string>(type: "text", nullable: true),
                    content = table.Column<string>(type: "text", nullable: true),
                    reasoning = table.Column<string>(type: "text", nullable: true),
                    reasoning_details_json = table.Column<string>(type: "text", nullable: true),
                    error = table.Column<string>(type: "text", nullable: true),
                    fecha_creacion = table.Column<DateTime>(type: "timestamp without time zone", nullable: false, defaultValueSql: "LOCALTIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_per_informacion_tecnica_llamadas_ia_linea_conversacion", x => x.id);
                    table.ForeignKey(
                        name: "fk_informacion_tecnica_ia_linea",
                        column: x => x.id_linea_conversacion,
                        principalTable: "per_lineas_conversacion",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_informacion_tecnica_ia_mensaje",
                        column: x => x.id_mensaje,
                        principalTable: "per_mensajes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_informacion_tecnica_ia_procesamiento",
                        column: x => x.id_procesamiento_interno_mensaje,
                        principalTable: "per_procesamientos_internos_mensaje",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "per_metadata_entradas_contexto_ia",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    id_linea_conversacion = table.Column<long>(type: "bigint", nullable: false),
                    id_mensaje = table.Column<long>(type: "bigint", nullable: true),
                    id_procesamiento_interno_mensaje = table.Column<long>(type: "bigint", nullable: true),
                    id_informacion_tecnica_llamada_ia = table.Column<long>(type: "bigint", nullable: true),
                    id_compactacion_contexto_incorporada = table.Column<long>(type: "bigint", nullable: true),
                    orden = table.Column<int>(type: "integer", nullable: false),
                    id_rol_contexto_ia = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    id_tipo_entrada_contexto_ia = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    contenido = table.Column<string>(type: "text", nullable: true),
                    tool_call_id = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    fecha_entrada = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    fecha_creacion = table.Column<DateTime>(type: "timestamp without time zone", nullable: false, defaultValueSql: "LOCALTIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_per_metadata_entradas_contexto_ia", x => x.id);
                    table.ForeignKey(
                        name: "fk_metadata_entradas_contexto_ia_compactacion",
                        column: x => x.id_compactacion_contexto_incorporada,
                        principalTable: "per_compactaciones_contexto_conversacion",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_metadata_entradas_contexto_ia_informacion",
                        column: x => x.id_informacion_tecnica_llamada_ia,
                        principalTable: "per_informacion_tecnica_llamadas_ia_linea_conversacion",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_metadata_entradas_contexto_ia_linea",
                        column: x => x.id_linea_conversacion,
                        principalTable: "per_lineas_conversacion",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_metadata_entradas_contexto_ia_mensaje",
                        column: x => x.id_mensaje,
                        principalTable: "per_mensajes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_metadata_entradas_contexto_ia_procesamiento",
                        column: x => x.id_procesamiento_interno_mensaje,
                        principalTable: "per_procesamientos_internos_mensaje",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_metadata_entradas_contexto_ia_rol",
                        column: x => x.id_rol_contexto_ia,
                        principalTable: "per_roles_contexto_ia",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_metadata_entradas_contexto_ia_tipo",
                        column: x => x.id_tipo_entrada_contexto_ia,
                        principalTable: "per_tipos_entrada_contexto_ia",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "per_ejecuciones_comando_contexto",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    id_ejecucion_anterior = table.Column<long>(type: "bigint", nullable: true),
                    id_linea_conversacion = table.Column<long>(type: "bigint", nullable: false),
                    id_procesamiento_interno_mensaje = table.Column<long>(type: "bigint", nullable: false),
                    id_metadata_entrada_decision_contexto_ia = table.Column<long>(type: "bigint", nullable: false),
                    id_metadata_entrada_resultado_contexto_ia = table.Column<long>(type: "bigint", nullable: true),
                    numero_intento = table.Column<int>(type: "integer", nullable: false),
                    proveedor_ejecucion = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    identificador_externo = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    codigo_comando = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    parametros_json = table.Column<string>(type: "text", nullable: false),
                    id_estado_ejecucion_comando_contexto = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    activa = table.Column<bool>(type: "boolean", nullable: false),
                    error = table.Column<string>(type: "text", nullable: true),
                    fecha_creacion = table.Column<DateTime>(type: "timestamp without time zone", nullable: false, defaultValueSql: "LOCALTIMESTAMP"),
                    fecha_inicio_encolado = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    fecha_encolado = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    fecha_finalizacion = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_per_ejecuciones_comando_contexto", x => x.id);
                    table.ForeignKey(
                        name: "fk_ejecuciones_comando_contexto_anterior",
                        column: x => x.id_ejecucion_anterior,
                        principalTable: "per_ejecuciones_comando_contexto",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_ejecuciones_comando_contexto_decision",
                        column: x => x.id_metadata_entrada_decision_contexto_ia,
                        principalTable: "per_metadata_entradas_contexto_ia",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_ejecuciones_comando_contexto_estado",
                        column: x => x.id_estado_ejecucion_comando_contexto,
                        principalTable: "per_estados_ejecucion_comando_contexto",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_ejecuciones_comando_contexto_linea",
                        column: x => x.id_linea_conversacion,
                        principalTable: "per_lineas_conversacion",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_ejecuciones_comando_contexto_procesamiento",
                        column: x => x.id_procesamiento_interno_mensaje,
                        principalTable: "per_procesamientos_internos_mensaje",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_ejecuciones_comando_contexto_resultado",
                        column: x => x.id_metadata_entrada_resultado_contexto_ia,
                        principalTable: "per_metadata_entradas_contexto_ia",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "per_canales_comunicacion",
                columns: new[] { "id", "canal", "descripcion" },
                values: new object[,]
                {
                    { 1, "whatsapp", "WhatsApp" },
                    { 2, "web", "Web" },
                    { 3, "api", "API" }
                });

            migrationBuilder.InsertData(
                table: "per_direcciones_mensaje",
                columns: new[] { "id", "descripcion" },
                values: new object[,]
                {
                    { "entrada", "Entrada" },
                    { "salida", "Salida" }
                });

            migrationBuilder.InsertData(
                table: "per_estados_ejecucion_comando_contexto",
                columns: new[] { "id", "descripcion" },
                values: new object[,]
                {
                    { "abandonada", "Ejecucion reemplazada por un reintento" },
                    { "abandonando", "Abandono del intento externo en curso" },
                    { "completada", "Ejecucion completada" },
                    { "encolada", "Encolada en el proveedor externo" },
                    { "encolando", "Solicitud de encolado iniciada" },
                    { "fallida", "Ejecucion terminada con error" },
                    { "incierta", "No se pudo determinar la ejecucion externa" },
                    { "preparada", "Preparada para encolar" }
                });

            migrationBuilder.InsertData(
                table: "per_estados_envio_mensaje",
                columns: new[] { "id", "descripcion" },
                values: new object[,]
                {
                    { "entregado", "Entregado" },
                    { "enviado", "Enviado" },
                    { "fallido", "Fallido" },
                    { "leido", "Leido" },
                    { "pendiente", "Pendiente" }
                });

            migrationBuilder.InsertData(
                table: "per_estados_procesamiento_interno_mensaje",
                columns: new[] { "id", "descripcion" },
                values: new object[,]
                {
                    { "en_proceso", "En proceso" },
                    { "error", "Error" },
                    { "pendiente", "Pendiente" },
                    { "procesado", "Procesado" }
                });

            migrationBuilder.InsertData(
                table: "per_roles_contexto_ia",
                columns: new[] { "id", "descripcion" },
                values: new object[,]
                {
                    { "assistant", "Asistente" },
                    { "system", "Sistema" },
                    { "tool", "Herramienta" },
                    { "user", "Usuario" }
                });

            migrationBuilder.InsertData(
                table: "per_tipos_contenido_archivo",
                columns: new[] { "id", "descripcion" },
                values: new object[,]
                {
                    { "application/pdf", "Documento PDF" },
                    { "audio/mpeg", "Audio MPEG" },
                    { "audio/ogg", "Audio OGG" },
                    { "image/jpeg", "Imagen JPEG" },
                    { "image/png", "Imagen PNG" },
                    { "video/mp4", "Video MP4" }
                });

            migrationBuilder.InsertData(
                table: "per_tipos_entrada_contexto_ia",
                columns: new[] { "id", "descripcion" },
                values: new object[,]
                {
                    { "decision_comando", "Decision de comando" },
                    { "decision_consulta_mensajes_linea_anterior", "Decision de consulta de mensajes de linea anterior" },
                    { "error_intencion", "Error de intencion" },
                    { "limite_ventana", "Limite de ventana" },
                    { "mensaje_entrada", "Mensaje de entrada" },
                    { "no_responder", "No responder" },
                    { "respuesta_final", "Respuesta final" },
                    { "resultado_comando", "Resultado de comando" },
                    { "resultado_consulta_mensajes_linea_anterior", "Resultado de consulta de mensajes de linea anterior" }
                });

            migrationBuilder.InsertData(
                table: "per_tipos_mensaje",
                columns: new[] { "id", "descripcion" },
                values: new object[,]
                {
                    { "audio", "Audio" },
                    { "documento", "Documento" },
                    { "imagen", "Imagen" },
                    { "texto", "Texto" },
                    { "ubicacion", "Ubicacion" },
                    { "video", "Video" }
                });

            migrationBuilder.InsertData(
                table: "per_tipos_participante_conversacion",
                columns: new[] { "id", "descripcion" },
                values: new object[,]
                {
                    { "api_cliente", "Cliente API" },
                    { "sesion", "Sesion" },
                    { "telefono", "Telefono" },
                    { "usuario", "Usuario" }
                });

            migrationBuilder.InsertData(
                table: "per_tipos_procesamiento_interno_mensaje",
                columns: new[] { "id", "descripcion" },
                values: new object[] { "orquestar_entrada", "Orquestar mensaje de entrada" });

            migrationBuilder.CreateIndex(
                name: "ix_compactaciones_contexto_anterior",
                table: "per_compactaciones_contexto_conversacion",
                column: "id_compactacion_contexto_anterior");

            migrationBuilder.CreateIndex(
                name: "ux_compactaciones_contexto_conversacion_version",
                table: "per_compactaciones_contexto_conversacion",
                columns: new[] { "id_conversacion", "version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_compactaciones_contexto_informacion_ia",
                table: "per_compactaciones_contexto_conversacion",
                column: "id_informacion_tecnica_llamada_ia",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_compactaciones_contexto_linea_origen",
                table: "per_compactaciones_contexto_conversacion",
                column: "id_linea_conversacion_origen",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_conversaciones_participantes_conversacion_activo",
                table: "per_conversaciones_participantes",
                columns: new[] { "id_conversacion", "activo" });

            migrationBuilder.CreateIndex(
                name: "uq_cuentas_canal_canal_cuenta",
                table: "per_cuentas_canal",
                columns: new[] { "id_canal_comunicacion", "cuenta" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_ejecuciones_comando_contexto_activa_procesamiento",
                table: "per_ejecuciones_comando_contexto",
                column: "id_procesamiento_interno_mensaje",
                unique: true,
                filter: "\"activa\" = TRUE");

            migrationBuilder.CreateIndex(
                name: "ux_ejecuciones_comando_contexto_anterior",
                table: "per_ejecuciones_comando_contexto",
                column: "id_ejecucion_anterior",
                unique: true,
                filter: "\"id_ejecucion_anterior\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ux_ejecuciones_comando_contexto_decision_intento",
                table: "per_ejecuciones_comando_contexto",
                columns: new[] { "id_metadata_entrada_decision_contexto_ia", "numero_intento" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_ejecuciones_comando_contexto_externa",
                table: "per_ejecuciones_comando_contexto",
                columns: new[] { "proveedor_ejecucion", "identificador_externo" },
                unique: true,
                filter: "\"identificador_externo\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ux_ejecuciones_comando_contexto_resultado",
                table: "per_ejecuciones_comando_contexto",
                column: "id_metadata_entrada_resultado_contexto_ia",
                unique: true,
                filter: "\"id_metadata_entrada_resultado_contexto_ia\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_envios_mensaje_estado_fecha",
                table: "per_envios_mensaje",
                columns: new[] { "id_estado_envio_mensaje", "fecha_creacion" });

            migrationBuilder.CreateIndex(
                name: "ix_informacion_tecnica_ia_linea_iteracion",
                table: "per_informacion_tecnica_llamadas_ia_linea_conversacion",
                columns: new[] { "id_linea_conversacion", "iteracion" });

            migrationBuilder.CreateIndex(
                name: "ix_informacion_tecnica_ia_procesamiento_iteracion",
                table: "per_informacion_tecnica_llamadas_ia_linea_conversacion",
                columns: new[] { "id_procesamiento_interno_mensaje", "iteracion" });

            migrationBuilder.CreateIndex(
                name: "ix_lineas_conversacion_conversacion_activa_fecha",
                table: "per_lineas_conversacion",
                columns: new[] { "id_conversacion", "activa", "fecha_ultima_actividad" });

            migrationBuilder.CreateIndex(
                name: "ux_lineas_conversacion_compactacion_contexto_inicial",
                table: "per_lineas_conversacion",
                column: "id_compactacion_contexto_inicial",
                unique: true,
                filter: "\"id_compactacion_contexto_inicial\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_mensajes_linea_fecha_id",
                table: "per_mensajes",
                columns: new[] { "id_linea_conversacion", "fecha_creacion", "id" });

            migrationBuilder.CreateIndex(
                name: "ux_mensajes_idempotencia",
                table: "per_mensajes",
                columns: new[] { "id_linea_conversacion", "id_direccion_mensaje", "identificador_externo_mensaje" },
                unique: true,
                filter: "identificador_externo_mensaje IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_metadata_entradas_ia_compactacion",
                table: "per_metadata_entradas_contexto_ia",
                column: "id_compactacion_contexto_incorporada");

            migrationBuilder.CreateIndex(
                name: "ix_metadata_entradas_ia_linea_orden",
                table: "per_metadata_entradas_contexto_ia",
                columns: new[] { "id_linea_conversacion", "orden" });

            migrationBuilder.CreateIndex(
                name: "ix_metadata_entradas_ia_procesamiento_orden",
                table: "per_metadata_entradas_contexto_ia",
                columns: new[] { "id_procesamiento_interno_mensaje", "orden" });

            migrationBuilder.CreateIndex(
                name: "uq_participantes_conversacion_tipo_identificador",
                table: "per_participantes_conversacion",
                columns: new[] { "id_tipo_participante_conversacion", "identificador_participante" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_procesamientos_internos_mensaje_estado_fecha",
                table: "per_procesamientos_internos_mensaje",
                columns: new[] { "id_estado_procesamiento_interno_mensaje", "fecha_creacion" });

            migrationBuilder.AddForeignKey(
                name: "fk_archivos_mensaje_mensaje",
                table: "per_archivos_mensaje",
                column: "id_mensaje",
                principalTable: "per_mensajes",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_compactaciones_contexto_informacion_ia",
                table: "per_compactaciones_contexto_conversacion",
                column: "id_informacion_tecnica_llamada_ia",
                principalTable: "per_informacion_tecnica_llamadas_ia_linea_conversacion",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_compactaciones_contexto_linea_origen",
                table: "per_compactaciones_contexto_conversacion",
                column: "id_linea_conversacion_origen",
                principalTable: "per_lineas_conversacion",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_informacion_tecnica_ia_mensaje",
                table: "per_informacion_tecnica_llamadas_ia_linea_conversacion");

            migrationBuilder.DropForeignKey(
                name: "fk_procesamientos_internos_mensaje_mensaje",
                table: "per_procesamientos_internos_mensaje");

            migrationBuilder.DropForeignKey(
                name: "fk_compactaciones_contexto_conversacion",
                table: "per_compactaciones_contexto_conversacion");

            migrationBuilder.DropForeignKey(
                name: "fk_lineas_conversacion_conversacion",
                table: "per_lineas_conversacion");

            migrationBuilder.DropForeignKey(
                name: "fk_compactaciones_contexto_informacion_ia",
                table: "per_compactaciones_contexto_conversacion");

            migrationBuilder.DropForeignKey(
                name: "fk_compactaciones_contexto_linea_origen",
                table: "per_compactaciones_contexto_conversacion");

            migrationBuilder.DropTable(
                name: "per_archivos_mensaje");

            migrationBuilder.DropTable(
                name: "per_conversaciones_participantes");

            migrationBuilder.DropTable(
                name: "per_ejecuciones_comando_contexto");

            migrationBuilder.DropTable(
                name: "per_envios_mensaje");

            migrationBuilder.DropTable(
                name: "per_tipos_contenido_archivo");

            migrationBuilder.DropTable(
                name: "per_participantes_conversacion");

            migrationBuilder.DropTable(
                name: "per_metadata_entradas_contexto_ia");

            migrationBuilder.DropTable(
                name: "per_estados_ejecucion_comando_contexto");

            migrationBuilder.DropTable(
                name: "per_estados_envio_mensaje");

            migrationBuilder.DropTable(
                name: "per_tipos_participante_conversacion");

            migrationBuilder.DropTable(
                name: "per_roles_contexto_ia");

            migrationBuilder.DropTable(
                name: "per_tipos_entrada_contexto_ia");

            migrationBuilder.DropTable(
                name: "per_mensajes");

            migrationBuilder.DropTable(
                name: "per_direcciones_mensaje");

            migrationBuilder.DropTable(
                name: "per_tipos_mensaje");

            migrationBuilder.DropTable(
                name: "per_conversaciones");

            migrationBuilder.DropTable(
                name: "per_cuentas_canal");

            migrationBuilder.DropTable(
                name: "per_canales_comunicacion");

            migrationBuilder.DropTable(
                name: "per_informacion_tecnica_llamadas_ia_linea_conversacion");

            migrationBuilder.DropTable(
                name: "per_procesamientos_internos_mensaje");

            migrationBuilder.DropTable(
                name: "per_estados_procesamiento_interno_mensaje");

            migrationBuilder.DropTable(
                name: "per_tipos_procesamiento_interno_mensaje");

            migrationBuilder.DropTable(
                name: "per_lineas_conversacion");

            migrationBuilder.DropTable(
                name: "per_compactaciones_contexto_conversacion");
        }
    }
}
