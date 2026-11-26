using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Matrimony.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Slice4Discovery : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Rows created before photo privacy existed were given an empty value; use the default instead.
            migrationBuilder.Sql("UPDATE member_profiles SET photo_visibility = 'AcceptedOnly' WHERE photo_visibility = '';");

            migrationBuilder.CreateTable(
                name: "blocks",
                columns: table => new
                {
                    blocker_id = table.Column<Guid>(type: "uuid", nullable: false),
                    blocked_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_blocks", x => new { x.blocker_id, x.blocked_id });
                    table.ForeignKey(
                        name: "fk_blocks_users_blocked_id",
                        column: x => x.blocked_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_blocks_users_blocker_id",
                        column: x => x.blocker_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "interests",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    sender_id = table.Column<Guid>(type: "uuid", nullable: false),
                    receiver_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_by_id = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_interests", x => x.id);
                    table.ForeignKey(
                        name: "fk_interests_users_receiver_id",
                        column: x => x.receiver_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_interests_users_sender_id",
                        column: x => x.sender_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "partner_preferences",
                columns: table => new
                {
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    age_min = table.Column<int>(type: "integer", nullable: true),
                    age_max = table.Column<int>(type: "integer", nullable: true),
                    height_min_cm = table.Column<int>(type: "integer", nullable: true),
                    height_max_cm = table.Column<int>(type: "integer", nullable: true),
                    income_min_lakh = table.Column<int>(type: "integer", nullable: true),
                    income_max_lakh = table.Column<int>(type: "integer", nullable: true),
                    marital_statuses = table.Column<string[]>(type: "character varying(20)[]", nullable: false),
                    mother_tongue_ids = table.Column<List<Guid>>(type: "uuid[]", nullable: false),
                    caste_ids = table.Column<List<Guid>>(type: "uuid[]", nullable: false),
                    sub_caste_ids = table.Column<List<Guid>>(type: "uuid[]", nullable: false),
                    star_ids = table.Column<List<Guid>>(type: "uuid[]", nullable: false),
                    rasi_ids = table.Column<List<Guid>>(type: "uuid[]", nullable: false),
                    education_ids = table.Column<List<Guid>>(type: "uuid[]", nullable: false),
                    occupation_type_ids = table.Column<List<Guid>>(type: "uuid[]", nullable: false),
                    occupation_ids = table.Column<List<Guid>>(type: "uuid[]", nullable: false),
                    diet_ids = table.Column<List<Guid>>(type: "uuid[]", nullable: false),
                    work_country_ids = table.Column<List<Guid>>(type: "uuid[]", nullable: false),
                    native_state_ids = table.Column<List<Guid>>(type: "uuid[]", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_partner_preferences", x => x.user_id);
                    table.ForeignKey(
                        name: "fk_partner_preferences_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "profile_reports",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    reporter_id = table.Column<Guid>(type: "uuid", nullable: false),
                    reported_id = table.Column<Guid>(type: "uuid", nullable: false),
                    reason = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    details = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    status = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_profile_reports", x => x.id);
                    table.ForeignKey(
                        name: "fk_profile_reports_users_reported_id",
                        column: x => x.reported_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_profile_reports_users_reporter_id",
                        column: x => x.reporter_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "shortlists",
                columns: table => new
                {
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    target_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_shortlists", x => new { x.user_id, x.target_user_id });
                    table.ForeignKey(
                        name: "fk_shortlists_users_target_user_id",
                        column: x => x.target_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_shortlists_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_blocks_blocked_id",
                table: "blocks",
                column: "blocked_id");

            migrationBuilder.CreateIndex(
                name: "ix_interests_receiver_id_status",
                table: "interests",
                columns: new[] { "receiver_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_interests_sender_id_created_at",
                table: "interests",
                columns: new[] { "sender_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_interests_sender_id_receiver_id",
                table: "interests",
                columns: new[] { "sender_id", "receiver_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_profile_reports_reported_id",
                table: "profile_reports",
                column: "reported_id");

            migrationBuilder.CreateIndex(
                name: "ix_profile_reports_reporter_id_created_at",
                table: "profile_reports",
                columns: new[] { "reporter_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_profile_reports_status_created_at",
                table: "profile_reports",
                columns: new[] { "status", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_shortlists_target_user_id",
                table: "shortlists",
                column: "target_user_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "blocks");

            migrationBuilder.DropTable(
                name: "interests");

            migrationBuilder.DropTable(
                name: "partner_preferences");

            migrationBuilder.DropTable(
                name: "profile_reports");

            migrationBuilder.DropTable(
                name: "shortlists");
        }
    }
}
