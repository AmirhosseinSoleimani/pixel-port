using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace PixelPort.Infrastructure.Persistence.Migrations;

[DbContext(typeof(StoreDb))]
[Migration("20261130000000_InitialDomainSchema")]
public sealed class InitialDomainSchema : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            CREATE TABLE "Users" (
                "Id" uuid PRIMARY KEY,
                "FirstName" varchar(100),
                "LastName" varchar(100),
                "ActiveSession" uuid,
                "PhoneNumber" varchar(20) NOT NULL,
                "Email" varchar(254),
                "BirthDate" date,
                "Gender" varchar(30),
                "SessionId" uuid,
                "CreatedAt" timestamptz NOT NULL,
                "UpdatedAt" timestamptz NOT NULL
            );
            CREATE UNIQUE INDEX "IX_Users_PhoneNumber" ON "Users" ("PhoneNumber");

            CREATE TABLE "Roles" (
                "Id" uuid PRIMARY KEY,
                "Title" varchar(100) NOT NULL,
                "Code" varchar(50) NOT NULL,
                "IsActive" boolean NOT NULL
            );
            CREATE UNIQUE INDEX "IX_Roles_Code" ON "Roles" ("Code");

            CREATE TABLE "OtpSessions" (
                "Id" uuid PRIMARY KEY,
                "PhoneNumber" varchar(20) NOT NULL,
                "CodeHash" varchar(128) NOT NULL,
                "CreatedAt" timestamptz NOT NULL,
                "ExpiresAt" timestamptz NOT NULL,
                "IsUsed" boolean NOT NULL,
                "FailedAttempts" integer NOT NULL,
                CONSTRAINT "CK_OtpSessions_FailedAttempts" CHECK ("FailedAttempts" >= 0)
            );
            CREATE INDEX "IX_OtpSessions_PhoneNumber_CreatedAt" ON "OtpSessions" ("PhoneNumber", "CreatedAt");
            CREATE INDEX "IX_OtpSessions_ExpiresAt" ON "OtpSessions" ("ExpiresAt");

            CREATE TABLE "UserSessions" (
                "Id" uuid PRIMARY KEY,
                "UserId" uuid NOT NULL REFERENCES "Users" ("Id") ON DELETE CASCADE,
                "CreatedAt" timestamptz NOT NULL,
                "ExpiresAt" timestamptz NOT NULL,
                "RevokeAt" timestamptz
            );
            CREATE INDEX "IX_UserSessions_UserId_ExpiresAt" ON "UserSessions" ("UserId", "ExpiresAt");
            CREATE INDEX "IX_UserSessions_UserId_RevokeAt" ON "UserSessions" ("UserId", "RevokeAt");

            CREATE TABLE "UserRoles" (
                "UserId" uuid NOT NULL REFERENCES "Users" ("Id") ON DELETE CASCADE,
                "RoleId" uuid NOT NULL REFERENCES "Roles" ("Id") ON DELETE CASCADE,
                PRIMARY KEY ("UserId", "RoleId")
            );
            CREATE INDEX "IX_UserRoles_RoleId" ON "UserRoles" ("RoleId");

            CREATE TABLE "Products" (
                "Id" uuid PRIMARY KEY,
                "Title" varchar(180) NOT NULL,
                "Code" varchar(120) NOT NULL,
                "IsPublished" boolean NOT NULL,
                "PublishedAt" timestamptz,
                "ReleaseDate" date,
                "CreatedAt" timestamptz NOT NULL,
                "UpdatedAt" timestamptz NOT NULL
            );
            CREATE UNIQUE INDEX "IX_Products_Code" ON "Products" ("Code");
            CREATE INDEX "IX_Products_IsPublished" ON "Products" ("IsPublished");
            CREATE INDEX "IX_Products_ReleaseDate" ON "Products" ("ReleaseDate");

            CREATE TABLE "ProductContents" (
                "ProductId" uuid PRIMARY KEY REFERENCES "Products" ("Id") ON DELETE CASCADE,
                "ContentJson" text NOT NULL,
                "SchemaVersion" integer NOT NULL,
                "UpdatedAt" timestamptz NOT NULL,
                CONSTRAINT "CK_ProductContents_SchemaVersion" CHECK ("SchemaVersion" > 0)
            );

            CREATE TABLE "ProductImages" (
                "Id" uuid PRIMARY KEY,
                "ProductId" uuid NOT NULL REFERENCES "Products" ("Id") ON DELETE CASCADE,
                "Url" varchar(2048) NOT NULL,
                "Type" integer NOT NULL,
                "SortOrder" integer NOT NULL,
                CONSTRAINT "CK_ProductImages_Type" CHECK ("Type" IN (1, 2))
            );
            CREATE INDEX "IX_ProductImages_ProductId_Type_SortOrder" ON "ProductImages" ("ProductId", "Type", "SortOrder");

            CREATE TABLE "Categories" (
                "Id" uuid PRIMARY KEY,
                "Name" varchar(100) NOT NULL,
                "Code" varchar(100) NOT NULL
            );
            CREATE UNIQUE INDEX "IX_Categories_Code" ON "Categories" ("Code");

            CREATE TABLE "Tags" (
                "Id" uuid PRIMARY KEY,
                "Title" varchar(100) NOT NULL,
                "Code" varchar(100) NOT NULL,
                "IsActive" boolean NOT NULL
            );
            CREATE UNIQUE INDEX "IX_Tags_Code" ON "Tags" ("Code");

            CREATE TABLE "ProductCategories" (
                "ProductId" uuid NOT NULL REFERENCES "Products" ("Id") ON DELETE CASCADE,
                "CategoryId" uuid NOT NULL REFERENCES "Categories" ("Id") ON DELETE RESTRICT,
                PRIMARY KEY ("ProductId", "CategoryId")
            );
            CREATE INDEX "IX_ProductCategories_CategoryId" ON "ProductCategories" ("CategoryId");

            CREATE TABLE "ProductTags" (
                "ProductId" uuid NOT NULL REFERENCES "Products" ("Id") ON DELETE CASCADE,
                "TagId" uuid NOT NULL REFERENCES "Tags" ("Id") ON DELETE CASCADE,
                "SortOrder" integer NOT NULL,
                PRIMARY KEY ("ProductId", "TagId")
            );
            CREATE INDEX "IX_ProductTags_TagId" ON "ProductTags" ("TagId");

            CREATE TABLE "ProductVariants" (
                "Id" uuid PRIMARY KEY,
                "ProductId" uuid NOT NULL REFERENCES "Products" ("Id") ON DELETE RESTRICT,
                "Platform" integer NOT NULL,
                "Capacity" integer NOT NULL,
                "BasePrice" numeric(18,2) NOT NULL,
                "DiscountAmount" numeric(18,2) NOT NULL,
                "StockQuantity" integer NOT NULL,
                CONSTRAINT "CK_ProductVariants_BasePrice" CHECK ("BasePrice" >= 0),
                CONSTRAINT "CK_ProductVariants_Discount" CHECK ("DiscountAmount" >= 0 AND "DiscountAmount" <= "BasePrice"),
                CONSTRAINT "CK_ProductVariants_Stock" CHECK ("StockQuantity" >= 0),
                CONSTRAINT "CK_ProductVariants_Platform" CHECK ("Platform" IN (1, 2)),
                CONSTRAINT "CK_ProductVariants_Capacity" CHECK ("Capacity" IN (1, 2, 3))
            );
            CREATE UNIQUE INDEX "IX_ProductVariants_ProductId_Platform_Capacity" ON "ProductVariants" ("ProductId", "Platform", "Capacity");

            CREATE TABLE "Carts" (
                "Id" uuid PRIMARY KEY,
                "UserId" uuid NOT NULL REFERENCES "Users" ("Id") ON DELETE CASCADE,
                "CreatedAt" timestamptz NOT NULL,
                "UpdatedAt" timestamptz NOT NULL
            );
            CREATE UNIQUE INDEX "IX_Carts_UserId" ON "Carts" ("UserId");

            CREATE TABLE "CartItems" (
                "Id" uuid PRIMARY KEY,
                "CartId" uuid NOT NULL REFERENCES "Carts" ("Id") ON DELETE CASCADE,
                "ProductVariantId" uuid NOT NULL REFERENCES "ProductVariants" ("Id") ON DELETE RESTRICT,
                "Quantity" integer NOT NULL,
                "CreatedAt" timestamptz NOT NULL,
                CONSTRAINT "CK_CartItems_Quantity" CHECK ("Quantity" > 0)
            );
            CREATE UNIQUE INDEX "IX_CartItems_CartId_ProductVariantId" ON "CartItems" ("CartId", "ProductVariantId");

            CREATE TABLE "Orders" (
                "Id" uuid PRIMARY KEY,
                "UserId" uuid NOT NULL REFERENCES "Users" ("Id") ON DELETE RESTRICT,
                "OrderNumber" varchar(50) NOT NULL,
                "Status" integer NOT NULL,
                "CreatedAt" timestamptz NOT NULL,
                "UpdatedAt" timestamptz NOT NULL,
                CONSTRAINT "CK_Orders_Status" CHECK ("Status" IN (1, 2, 3, 4))
            );
            CREATE UNIQUE INDEX "IX_Orders_OrderNumber" ON "Orders" ("OrderNumber");
            CREATE INDEX "IX_Orders_UserId_Status_CreatedAt" ON "Orders" ("UserId", "Status", "CreatedAt");

            CREATE TABLE "OrderItems" (
                "Id" uuid PRIMARY KEY,
                "OrderId" uuid NOT NULL REFERENCES "Orders" ("Id") ON DELETE CASCADE,
                "ProductVariantId" uuid NOT NULL REFERENCES "ProductVariants" ("Id") ON DELETE RESTRICT,
                "Platform" integer NOT NULL,
                "CapacityType" integer NOT NULL,
                "Quantity" integer NOT NULL,
                "UnitBasePrice" numeric(18,2) NOT NULL,
                "UnitDiscountAmount" numeric(18,2) NOT NULL,
                CONSTRAINT "CK_OrderItems_Quantity" CHECK ("Quantity" > 0),
                CONSTRAINT "CK_OrderItems_BasePrice" CHECK ("UnitBasePrice" >= 0),
                CONSTRAINT "CK_OrderItems_Discount" CHECK ("UnitDiscountAmount" >= 0 AND "UnitDiscountAmount" <= "UnitBasePrice"),
                CONSTRAINT "CK_OrderItems_Platform" CHECK ("Platform" IN (1, 2)),
                CONSTRAINT "CK_OrderItems_Capacity" CHECK ("CapacityType" IN (1, 2, 3))
            );
            CREATE INDEX "IX_OrderItems_OrderId" ON "OrderItems" ("OrderId");
            CREATE INDEX "IX_OrderItems_ProductVariantId" ON "OrderItems" ("ProductVariantId");

            CREATE TABLE "Payments" (
                "Id" uuid PRIMARY KEY,
                "OrderId" uuid NOT NULL REFERENCES "Orders" ("Id") ON DELETE RESTRICT,
                "Amount" numeric(18,2) NOT NULL,
                "Status" integer NOT NULL,
                "Gateway" varchar(50),
                "GatewayRequestId" varchar(100),
                "GatewayReferenceId" varchar(100),
                "CreatedAt" timestamptz NOT NULL,
                "PaidAt" timestamptz NOT NULL,
                CONSTRAINT "CK_Payments_Amount" CHECK ("Amount" >= 0),
                CONSTRAINT "CK_Payments_Status" CHECK ("Status" IN (1, 2, 3, 4))
            );
            CREATE INDEX "IX_Payments_OrderId" ON "Payments" ("OrderId");
            CREATE INDEX "IX_Payments_Status_CreatedAt" ON "Payments" ("Status", "CreatedAt");
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DROP TABLE IF EXISTS "Payments";
            DROP TABLE IF EXISTS "OrderItems";
            DROP TABLE IF EXISTS "Orders";
            DROP TABLE IF EXISTS "CartItems";
            DROP TABLE IF EXISTS "Carts";
            DROP TABLE IF EXISTS "ProductVariants";
            DROP TABLE IF EXISTS "ProductTags";
            DROP TABLE IF EXISTS "ProductCategories";
            DROP TABLE IF EXISTS "Tags";
            DROP TABLE IF EXISTS "Categories";
            DROP TABLE IF EXISTS "ProductImages";
            DROP TABLE IF EXISTS "ProductContents";
            DROP TABLE IF EXISTS "Products";
            DROP TABLE IF EXISTS "UserRoles";
            DROP TABLE IF EXISTS "UserSessions";
            DROP TABLE IF EXISTS "OtpSessions";
            DROP TABLE IF EXISTS "Roles";
            DROP TABLE IF EXISTS "Users";
            """);
    }
}