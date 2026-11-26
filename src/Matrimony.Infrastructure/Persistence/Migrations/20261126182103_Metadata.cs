using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Matrimony.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Metadata : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "mother_tongue",
                table: "member_profiles");

            migrationBuilder.AddColumn<Guid>(
                name: "mother_tongue_id",
                table: "member_profiles",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "audit_logs",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    actor_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    action = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    details = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_audit_logs", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "metadata_options",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    category = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    normalized_name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    code = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    parent_id = table.Column<Guid>(type: "uuid", nullable: true),
                    display_order = table.Column<int>(type: "integer", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_metadata_options", x => x.id);
                    table.ForeignKey(
                        name: "fk_metadata_options_metadata_options_parent_id",
                        column: x => x.parent_id,
                        principalTable: "metadata_options",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_member_profiles_mother_tongue_id",
                table: "member_profiles",
                column: "mother_tongue_id");

            migrationBuilder.CreateIndex(
                name: "ix_audit_logs_created_at",
                table: "audit_logs",
                column: "created_at");

            migrationBuilder.CreateIndex(
                name: "ix_metadata_options_category_parent_id_display_order",
                table: "metadata_options",
                columns: new[] { "category", "parent_id", "display_order" });

            migrationBuilder.CreateIndex(
                name: "ix_metadata_options_category_parent_id_normalized_name",
                table: "metadata_options",
                columns: new[] { "category", "parent_id", "normalized_name" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.CreateIndex(
                name: "ix_metadata_options_parent_id",
                table: "metadata_options",
                column: "parent_id");

            migrationBuilder.AddForeignKey(
                name: "fk_member_profiles_metadata_options_mother_tongue_id",
                table: "member_profiles",
                column: "mother_tongue_id",
                principalTable: "metadata_options",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_member_profiles_metadata_options_mother_tongue_id",
                table: "member_profiles");

            migrationBuilder.DropTable(
                name: "audit_logs");

            migrationBuilder.DropTable(
                name: "metadata_options");

            migrationBuilder.DropIndex(
                name: "ix_member_profiles_mother_tongue_id",
                table: "member_profiles");

            migrationBuilder.DropColumn(
                name: "mother_tongue_id",
                table: "member_profiles");

            migrationBuilder.AddColumn<string>(
                name: "mother_tongue",
                table: "member_profiles",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);
        }
    }
}
