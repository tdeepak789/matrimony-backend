using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Matrimony.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ProfileDetailsAndPhotos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "about",
                table: "member_profiles",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "annual_income_lakh",
                table: "member_profiles",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "caste_id",
                table: "member_profiles",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "diet_id",
                table: "member_profiles",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "education_id",
                table: "member_profiles",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "gothram",
                table: "member_profiles",
                type: "character varying(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "native_city_id",
                table: "member_profiles",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "native_state_id",
                table: "member_profiles",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "native_town_id",
                table: "member_profiles",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "occupation_id",
                table: "member_profiles",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "occupation_type_id",
                table: "member_profiles",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "photo_visibility",
                table: "member_profiles",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<Guid>(
                name: "rasi_id",
                table: "member_profiles",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "star_id",
                table: "member_profiles",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "sub_caste_id",
                table: "member_profiles",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "work_city_id",
                table: "member_profiles",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "work_city_text",
                table: "member_profiles",
                type: "character varying(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "work_country_id",
                table: "member_profiles",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "work_state_id",
                table: "member_profiles",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "work_town_id",
                table: "member_profiles",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "profile_photos",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    large_key = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    thumb_key = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    width = table.Column<int>(type: "integer", nullable: false),
                    height = table.Column<int>(type: "integer", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_profile_photos", x => x.id);
                    table.ForeignKey(
                        name: "fk_profile_photos_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_member_profiles_caste_id",
                table: "member_profiles",
                column: "caste_id");

            migrationBuilder.CreateIndex(
                name: "ix_member_profiles_diet_id",
                table: "member_profiles",
                column: "diet_id");

            migrationBuilder.CreateIndex(
                name: "ix_member_profiles_education_id",
                table: "member_profiles",
                column: "education_id");

            migrationBuilder.CreateIndex(
                name: "ix_member_profiles_native_city_id",
                table: "member_profiles",
                column: "native_city_id");

            migrationBuilder.CreateIndex(
                name: "ix_member_profiles_native_state_id",
                table: "member_profiles",
                column: "native_state_id");

            migrationBuilder.CreateIndex(
                name: "ix_member_profiles_native_town_id",
                table: "member_profiles",
                column: "native_town_id");

            migrationBuilder.CreateIndex(
                name: "ix_member_profiles_occupation_id",
                table: "member_profiles",
                column: "occupation_id");

            migrationBuilder.CreateIndex(
                name: "ix_member_profiles_occupation_type_id",
                table: "member_profiles",
                column: "occupation_type_id");

            migrationBuilder.CreateIndex(
                name: "ix_member_profiles_rasi_id",
                table: "member_profiles",
                column: "rasi_id");

            migrationBuilder.CreateIndex(
                name: "ix_member_profiles_star_id",
                table: "member_profiles",
                column: "star_id");

            migrationBuilder.CreateIndex(
                name: "ix_member_profiles_sub_caste_id",
                table: "member_profiles",
                column: "sub_caste_id");

            migrationBuilder.CreateIndex(
                name: "ix_member_profiles_work_city_id",
                table: "member_profiles",
                column: "work_city_id");

            migrationBuilder.CreateIndex(
                name: "ix_member_profiles_work_country_id",
                table: "member_profiles",
                column: "work_country_id");

            migrationBuilder.CreateIndex(
                name: "ix_member_profiles_work_state_id",
                table: "member_profiles",
                column: "work_state_id");

            migrationBuilder.CreateIndex(
                name: "ix_member_profiles_work_town_id",
                table: "member_profiles",
                column: "work_town_id");

            migrationBuilder.CreateIndex(
                name: "ix_profile_photos_user_id_sort_order",
                table: "profile_photos",
                columns: new[] { "user_id", "sort_order" });

            migrationBuilder.AddForeignKey(
                name: "fk_member_profiles_metadata_options_caste_id",
                table: "member_profiles",
                column: "caste_id",
                principalTable: "metadata_options",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_member_profiles_metadata_options_diet_id",
                table: "member_profiles",
                column: "diet_id",
                principalTable: "metadata_options",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_member_profiles_metadata_options_education_id",
                table: "member_profiles",
                column: "education_id",
                principalTable: "metadata_options",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_member_profiles_metadata_options_native_city_id",
                table: "member_profiles",
                column: "native_city_id",
                principalTable: "metadata_options",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_member_profiles_metadata_options_native_state_id",
                table: "member_profiles",
                column: "native_state_id",
                principalTable: "metadata_options",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_member_profiles_metadata_options_native_town_id",
                table: "member_profiles",
                column: "native_town_id",
                principalTable: "metadata_options",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_member_profiles_metadata_options_occupation_id",
                table: "member_profiles",
                column: "occupation_id",
                principalTable: "metadata_options",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_member_profiles_metadata_options_occupation_type_id",
                table: "member_profiles",
                column: "occupation_type_id",
                principalTable: "metadata_options",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_member_profiles_metadata_options_rasi_id",
                table: "member_profiles",
                column: "rasi_id",
                principalTable: "metadata_options",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_member_profiles_metadata_options_star_id",
                table: "member_profiles",
                column: "star_id",
                principalTable: "metadata_options",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_member_profiles_metadata_options_sub_caste_id",
                table: "member_profiles",
                column: "sub_caste_id",
                principalTable: "metadata_options",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_member_profiles_metadata_options_work_city_id",
                table: "member_profiles",
                column: "work_city_id",
                principalTable: "metadata_options",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_member_profiles_metadata_options_work_country_id",
                table: "member_profiles",
                column: "work_country_id",
                principalTable: "metadata_options",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_member_profiles_metadata_options_work_state_id",
                table: "member_profiles",
                column: "work_state_id",
                principalTable: "metadata_options",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_member_profiles_metadata_options_work_town_id",
                table: "member_profiles",
                column: "work_town_id",
                principalTable: "metadata_options",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_member_profiles_metadata_options_caste_id",
                table: "member_profiles");

            migrationBuilder.DropForeignKey(
                name: "fk_member_profiles_metadata_options_diet_id",
                table: "member_profiles");

            migrationBuilder.DropForeignKey(
                name: "fk_member_profiles_metadata_options_education_id",
                table: "member_profiles");

            migrationBuilder.DropForeignKey(
                name: "fk_member_profiles_metadata_options_native_city_id",
                table: "member_profiles");

            migrationBuilder.DropForeignKey(
                name: "fk_member_profiles_metadata_options_native_state_id",
                table: "member_profiles");

            migrationBuilder.DropForeignKey(
                name: "fk_member_profiles_metadata_options_native_town_id",
                table: "member_profiles");

            migrationBuilder.DropForeignKey(
                name: "fk_member_profiles_metadata_options_occupation_id",
                table: "member_profiles");

            migrationBuilder.DropForeignKey(
                name: "fk_member_profiles_metadata_options_occupation_type_id",
                table: "member_profiles");

            migrationBuilder.DropForeignKey(
                name: "fk_member_profiles_metadata_options_rasi_id",
                table: "member_profiles");

            migrationBuilder.DropForeignKey(
                name: "fk_member_profiles_metadata_options_star_id",
                table: "member_profiles");

            migrationBuilder.DropForeignKey(
                name: "fk_member_profiles_metadata_options_sub_caste_id",
                table: "member_profiles");

            migrationBuilder.DropForeignKey(
                name: "fk_member_profiles_metadata_options_work_city_id",
                table: "member_profiles");

            migrationBuilder.DropForeignKey(
                name: "fk_member_profiles_metadata_options_work_country_id",
                table: "member_profiles");

            migrationBuilder.DropForeignKey(
                name: "fk_member_profiles_metadata_options_work_state_id",
                table: "member_profiles");

            migrationBuilder.DropForeignKey(
                name: "fk_member_profiles_metadata_options_work_town_id",
                table: "member_profiles");

            migrationBuilder.DropTable(
                name: "profile_photos");

            migrationBuilder.DropIndex(
                name: "ix_member_profiles_caste_id",
                table: "member_profiles");

            migrationBuilder.DropIndex(
                name: "ix_member_profiles_diet_id",
                table: "member_profiles");

            migrationBuilder.DropIndex(
                name: "ix_member_profiles_education_id",
                table: "member_profiles");

            migrationBuilder.DropIndex(
                name: "ix_member_profiles_native_city_id",
                table: "member_profiles");

            migrationBuilder.DropIndex(
                name: "ix_member_profiles_native_state_id",
                table: "member_profiles");

            migrationBuilder.DropIndex(
                name: "ix_member_profiles_native_town_id",
                table: "member_profiles");

            migrationBuilder.DropIndex(
                name: "ix_member_profiles_occupation_id",
                table: "member_profiles");

            migrationBuilder.DropIndex(
                name: "ix_member_profiles_occupation_type_id",
                table: "member_profiles");

            migrationBuilder.DropIndex(
                name: "ix_member_profiles_rasi_id",
                table: "member_profiles");

            migrationBuilder.DropIndex(
                name: "ix_member_profiles_star_id",
                table: "member_profiles");

            migrationBuilder.DropIndex(
                name: "ix_member_profiles_sub_caste_id",
                table: "member_profiles");

            migrationBuilder.DropIndex(
                name: "ix_member_profiles_work_city_id",
                table: "member_profiles");

            migrationBuilder.DropIndex(
                name: "ix_member_profiles_work_country_id",
                table: "member_profiles");

            migrationBuilder.DropIndex(
                name: "ix_member_profiles_work_state_id",
                table: "member_profiles");

            migrationBuilder.DropIndex(
                name: "ix_member_profiles_work_town_id",
                table: "member_profiles");

            migrationBuilder.DropColumn(
                name: "about",
                table: "member_profiles");

            migrationBuilder.DropColumn(
                name: "annual_income_lakh",
                table: "member_profiles");

            migrationBuilder.DropColumn(
                name: "caste_id",
                table: "member_profiles");

            migrationBuilder.DropColumn(
                name: "diet_id",
                table: "member_profiles");

            migrationBuilder.DropColumn(
                name: "education_id",
                table: "member_profiles");

            migrationBuilder.DropColumn(
                name: "gothram",
                table: "member_profiles");

            migrationBuilder.DropColumn(
                name: "native_city_id",
                table: "member_profiles");

            migrationBuilder.DropColumn(
                name: "native_state_id",
                table: "member_profiles");

            migrationBuilder.DropColumn(
                name: "native_town_id",
                table: "member_profiles");

            migrationBuilder.DropColumn(
                name: "occupation_id",
                table: "member_profiles");

            migrationBuilder.DropColumn(
                name: "occupation_type_id",
                table: "member_profiles");

            migrationBuilder.DropColumn(
                name: "photo_visibility",
                table: "member_profiles");

            migrationBuilder.DropColumn(
                name: "rasi_id",
                table: "member_profiles");

            migrationBuilder.DropColumn(
                name: "star_id",
                table: "member_profiles");

            migrationBuilder.DropColumn(
                name: "sub_caste_id",
                table: "member_profiles");

            migrationBuilder.DropColumn(
                name: "work_city_id",
                table: "member_profiles");

            migrationBuilder.DropColumn(
                name: "work_city_text",
                table: "member_profiles");

            migrationBuilder.DropColumn(
                name: "work_country_id",
                table: "member_profiles");

            migrationBuilder.DropColumn(
                name: "work_state_id",
                table: "member_profiles");

            migrationBuilder.DropColumn(
                name: "work_town_id",
                table: "member_profiles");
        }
    }
}
