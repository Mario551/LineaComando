using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PER.Mensajeria.Datos.Infobip.Migraciones.SqlServer
{
    /// <inheritdoc />
    public partial class _0002_ColumnasReservadasSqlServer : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "per_ck_reaction_messages_action",
                table: "per_reaction_messages_infobip");

            migrationBuilder.DropIndex(
                name: "per_uk_flow_response_nodes_root_key",
                table: "per_flow_response_nodes_infobip");

            migrationBuilder.DropIndex(
                name: "per_uk_flow_response_nodes_sibling_key",
                table: "per_flow_response_nodes_infobip");

            migrationBuilder.DropCheckConstraint(
                name: "per_ck_flow_response_nodes_key_or_index",
                table: "per_flow_response_nodes_infobip");

            migrationBuilder.DropCheckConstraint(
                name: "per_ck_flow_response_nodes_root_key",
                table: "per_flow_response_nodes_infobip");

            migrationBuilder.RenameColumn(
                name: "action",
                table: "per_reaction_messages_infobip",
                newName: "reaction_action");

            migrationBuilder.RenameColumn(
                name: "key",
                table: "per_flow_response_nodes_infobip",
                newName: "node_key");

            migrationBuilder.AddCheckConstraint(
                name: "per_ck_reaction_messages_action",
                table: "per_reaction_messages_infobip",
                sql: "reaction_action IS NULL OR reaction_action IN ('ADDED', 'REMOVED')");

            migrationBuilder.CreateIndex(
                name: "per_uk_flow_response_nodes_root_key",
                table: "per_flow_response_nodes_infobip",
                columns: new[] { "record_id_flow_reply_messages_infobip", "node_key" },
                unique: true,
                filter: "record_id_flow_response_nodes_infobip_parent IS NULL AND node_key IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "per_uk_flow_response_nodes_sibling_key",
                table: "per_flow_response_nodes_infobip",
                columns: new[] { "record_id_flow_reply_messages_infobip", "record_id_flow_response_nodes_infobip_parent", "node_key" },
                unique: true,
                filter: "record_id_flow_response_nodes_infobip_parent IS NOT NULL AND node_key IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "per_ck_flow_response_nodes_key_or_index",
                table: "per_flow_response_nodes_infobip",
                sql: "((node_key IS NOT NULL AND element_index IS NULL) OR (node_key IS NULL AND element_index IS NOT NULL))");

            migrationBuilder.AddCheckConstraint(
                name: "per_ck_flow_response_nodes_root_key",
                table: "per_flow_response_nodes_infobip",
                sql: "record_id_flow_response_nodes_infobip_parent IS NOT NULL OR node_key IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "per_ck_reaction_messages_action",
                table: "per_reaction_messages_infobip");

            migrationBuilder.DropIndex(
                name: "per_uk_flow_response_nodes_root_key",
                table: "per_flow_response_nodes_infobip");

            migrationBuilder.DropIndex(
                name: "per_uk_flow_response_nodes_sibling_key",
                table: "per_flow_response_nodes_infobip");

            migrationBuilder.DropCheckConstraint(
                name: "per_ck_flow_response_nodes_key_or_index",
                table: "per_flow_response_nodes_infobip");

            migrationBuilder.DropCheckConstraint(
                name: "per_ck_flow_response_nodes_root_key",
                table: "per_flow_response_nodes_infobip");

            migrationBuilder.RenameColumn(
                name: "reaction_action",
                table: "per_reaction_messages_infobip",
                newName: "action");

            migrationBuilder.RenameColumn(
                name: "node_key",
                table: "per_flow_response_nodes_infobip",
                newName: "key");

            migrationBuilder.AddCheckConstraint(
                name: "per_ck_reaction_messages_action",
                table: "per_reaction_messages_infobip",
                sql: "[action] IS NULL OR [action] IN ('ADDED', 'REMOVED')");

            migrationBuilder.CreateIndex(
                name: "per_uk_flow_response_nodes_root_key",
                table: "per_flow_response_nodes_infobip",
                columns: new[] { "record_id_flow_reply_messages_infobip", "key" },
                unique: true,
                filter: "record_id_flow_response_nodes_infobip_parent IS NULL AND [key] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "per_uk_flow_response_nodes_sibling_key",
                table: "per_flow_response_nodes_infobip",
                columns: new[] { "record_id_flow_reply_messages_infobip", "record_id_flow_response_nodes_infobip_parent", "key" },
                unique: true,
                filter: "record_id_flow_response_nodes_infobip_parent IS NOT NULL AND [key] IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "per_ck_flow_response_nodes_key_or_index",
                table: "per_flow_response_nodes_infobip",
                sql: "(([key] IS NOT NULL AND element_index IS NULL) OR ([key] IS NULL AND element_index IS NOT NULL))");

            migrationBuilder.AddCheckConstraint(
                name: "per_ck_flow_response_nodes_root_key",
                table: "per_flow_response_nodes_infobip",
                sql: "record_id_flow_response_nodes_infobip_parent IS NOT NULL OR [key] IS NOT NULL");
        }
    }
}
