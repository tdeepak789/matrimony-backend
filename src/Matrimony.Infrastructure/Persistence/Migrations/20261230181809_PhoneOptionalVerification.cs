using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Matrimony.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PhoneOptionalVerification : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // The sign-in name moves from the mobile number to the email (mobile numbers sign in only once verified).
            migrationBuilder.Sql("UPDATE users SET user_name = lower(email), normalized_user_name = upper(email);");
            migrationBuilder.CreateIndex(
                name: "ux_users_verified_phone",
                table: "users",
                column: "phone_number",
                unique: true,
                filter: "phone_number_confirmed");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ux_users_verified_phone",
                table: "users");
        }
    }
}
