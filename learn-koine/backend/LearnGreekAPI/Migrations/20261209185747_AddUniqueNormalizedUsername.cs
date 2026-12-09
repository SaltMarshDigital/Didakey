using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LearnGreekAPI.Migrations
{
    /// <inheritdoc />
    public partial class AddUniqueNormalizedUsername : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Existing Username and PasswordHash values are left untouched: this
            // only adds a column derived from Username and indexes it.
            migrationBuilder.AddColumn<string>(
                name: "NormalizedUsername",
                table: "Users",
                type: "text",
                nullable: true);

            // Backfill: trimmed, lower-cased and final sigma folded, matching
            // UserService.NormalizeUsername.
            // lower() is the function the old case-insensitive lookup already used
            // on the stored side, so existing accounts match exactly as before.
            migrationBuilder.Sql("""
                UPDATE "Users"
                SET "NormalizedUsername" = replace(lower(regexp_replace("Username", '^[[:space:]]+|[[:space:]]+$', '', 'g')), 'ς', 'σ');
                """);

            // Refuse to continue, rather than delete anything, if existing accounts
            // collide. The migration runs in a transaction, so this rolls it back.
            migrationBuilder.Sql("""
                DO $$
                DECLARE
                    duplicates text;
                BEGIN
                    SELECT string_agg(format('%L (%s accounts)', "NormalizedUsername", n), ', ')
                    INTO duplicates
                    FROM (
                        SELECT "NormalizedUsername", count(*) AS n
                        FROM "Users"
                        GROUP BY "NormalizedUsername"
                        HAVING count(*) > 1
                    ) d;

                    IF duplicates IS NOT NULL THEN
                        RAISE EXCEPTION 'Cannot add a unique index on usernames: these usernames are shared by more than one account, ignoring case and surrounding whitespace: %. Rename or merge those accounts by hand, then deploy again.', duplicates;
                    END IF;
                END
                $$;
                """);

            migrationBuilder.AlterColumn<string>(
                name: "NormalizedUsername",
                table: "Users",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Users_NormalizedUsername",
                table: "Users",
                column: "NormalizedUsername",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Users_NormalizedUsername",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "NormalizedUsername",
                table: "Users");
        }
    }
}
