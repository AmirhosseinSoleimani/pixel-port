using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace PixelPort.Infrastructure.Persistence.Migrations;

[DbContext(typeof(StoreDb))]
[Migration("20261112000000_InitialCreate")]
public sealed class InitialCreate : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            CREATE TABLE "Users" (
                "Id" uuid PRIMARY KEY,
                "FirstName" varchar(100), "LastName" varchar(100),
                "PhoneNumber" varchar(20) NOT NULL,
                "Email" varchar(254), "BirthDate" date, "Gender" varchar(30),
                "Role" integer NOT NULL, "SessionId" uuid,
                "CreatedAt" timestamptz NOT NULL, "UpdatedAt" timestamptz NOT NULL
            );
            CREATE UNIQUE INDEX "IX_Users_PhoneNumber" ON "Users" ("PhoneNumber");
            CREATE UNIQUE INDEX "IX_Users_SessionId" ON "Users" ("SessionId");

            CREATE TABLE "OtpSessions" (
                "Id" uuid PRIMARY KEY, "PhoneNumber" varchar(20) NOT NULL,
                "Code" varchar(10) NOT NULL, "CreatedAt" timestamptz NOT NULL,
                "ExpiresAt" timestamptz NOT NULL, "IsUsed" boolean NOT NULL,
                "FailedAttempts" integer NOT NULL
            );
            CREATE INDEX "IX_OtpSessions_PhoneNumber_CreatedAt" ON "OtpSessions" ("PhoneNumber", "CreatedAt");

            CREATE TABLE "Products" (
                "Id" uuid PRIMARY KEY,
                "Title" varchar(180) NOT NULL, "Slug" varchar(120) NOT NULL,
                "ShortDescription" varchar(1000) NOT NULL, "ContentHtml" text NOT NULL,
                "CoverImageUrl" varchar(2048) NOT NULL, "ReleaseDate" date NOT NULL,
                "IsPublished" boolean NOT NULL, "IsFeatured" boolean NOT NULL,
                "PublishedAt" timestamptz,
                "CreatedAt" timestamptz NOT NULL, "UpdatedAt" timestamptz NOT NULL
            );
            CREATE UNIQUE INDEX "IX_Products_Slug" ON "Products" ("Slug");
            CREATE INDEX "IX_Products_ReleaseDate" ON "Products" ("ReleaseDate");
            CREATE INDEX "IX_Products_PublishedAt" ON "Products" ("PublishedAt");
            CREATE INDEX "IX_Products_IsPublished_IsFeatured" ON "Products" ("IsPublished", "IsFeatured");

            CREATE TABLE "Categories" (
                "Id" uuid PRIMARY KEY, "Name" varchar(100) NOT NULL, "Slug" varchar(120) NOT NULL
            );
            CREATE UNIQUE INDEX "IX_Categories_Slug" ON "Categories" ("Slug");

            CREATE TABLE "ProductCategories" (
                "ProductId" uuid NOT NULL, "CategoryId" uuid NOT NULL,
                CONSTRAINT "PK_ProductCategories" PRIMARY KEY ("ProductId", "CategoryId"),
                CONSTRAINT "FK_PC_Product" FOREIGN KEY ("ProductId") REFERENCES "Products" ("Id") ON DELETE CASCADE,
                CONSTRAINT "FK_PC_Category" FOREIGN KEY ("CategoryId") REFERENCES "Categories" ("Id") ON DELETE RESTRICT
            );
            CREATE INDEX "IX_ProductCategories_CategoryId" ON "ProductCategories" ("CategoryId");

            CREATE TABLE "ProductImages" (
                "Id" uuid PRIMARY KEY, "ProductId" uuid NOT NULL,
                "ImageUrl" varchar(2048) NOT NULL, "SortOrder" integer NOT NULL,
                CONSTRAINT "FK_ProductImages_Product" FOREIGN KEY ("ProductId") REFERENCES "Products" ("Id") ON DELETE CASCADE
            );
            CREATE INDEX "IX_ProductImages_ProductId_SortOrder" ON "ProductImages" ("ProductId", "SortOrder");

            CREATE TABLE "ProductOffers" (
                "Id" uuid PRIMARY KEY, "ProductId" uuid NOT NULL,
                "Platform" integer NOT NULL, "Capacity" integer NOT NULL,
                "BasePrice" numeric(18,2) NOT NULL, "DiscountPercent" numeric(5,2) NOT NULL,
                "StockQuantity" integer NOT NULL, "IsActive" boolean NOT NULL,
                "DemoAccessInformation" varchar(500),
                CONSTRAINT "FK_Offers_Product" FOREIGN KEY ("ProductId") REFERENCES "Products" ("Id") ON DELETE RESTRICT,
                CONSTRAINT "CK_Offer_Price" CHECK ("BasePrice" >= 0),
                CONSTRAINT "CK_Offer_Discount" CHECK ("DiscountPercent" >= 0 AND "DiscountPercent" <= 100),
                CONSTRAINT "CK_Offer_Stock" CHECK ("StockQuantity" >= 0),
                CONSTRAINT "CK_Offer_Capacity" CHECK ("Capacity" >= 1 AND "Capacity" <= 10)
            );
            CREATE UNIQUE INDEX "IX_ProductOffers_ProductId_Platform_Capacity" ON "ProductOffers" ("ProductId", "Platform", "Capacity");
            CREATE INDEX "IX_ProductOffers_IsActive_StockQuantity" ON "ProductOffers" ("IsActive", "StockQuantity");

            CREATE TABLE "CartItems" (
                "Id" uuid PRIMARY KEY, "UserId" uuid NOT NULL,
                "ProductOfferId" uuid NOT NULL, "Quantity" integer NOT NULL,
                CONSTRAINT "FK_Cart_User" FOREIGN KEY ("UserId") REFERENCES "Users" ("Id") ON DELETE CASCADE,
                CONSTRAINT "FK_Cart_Offer" FOREIGN KEY ("ProductOfferId") REFERENCES "ProductOffers" ("Id") ON DELETE RESTRICT,
                CONSTRAINT "CK_Cart_Quantity" CHECK ("Quantity" > 0 AND "Quantity" <= 10)
            );
            CREATE UNIQUE INDEX "IX_CartItems_UserId_ProductOfferId" ON "CartItems" ("UserId", "ProductOfferId");

            CREATE TABLE "Orders" (
                "Id" uuid PRIMARY KEY, "OrderNumber" varchar(50) NOT NULL,
                "UserId" uuid NOT NULL, "Status" integer NOT NULL,
                "TotalAmount" numeric(18,2) NOT NULL,
                "CreatedAt" timestamptz NOT NULL, "PaidAt" timestamptz,
                CONSTRAINT "FK_Order_User" FOREIGN KEY ("UserId") REFERENCES "Users" ("Id") ON DELETE RESTRICT
            );
            CREATE UNIQUE INDEX "IX_Orders_OrderNumber" ON "Orders" ("OrderNumber");
            CREATE INDEX "IX_Orders_UserId_Status_CreatedAt" ON "Orders" ("UserId", "Status", "CreatedAt");

            CREATE TABLE "OrderItems" (
                "Id" uuid PRIMARY KEY, "OrderId" uuid NOT NULL, "ProductId" uuid NOT NULL,
                "ProductOfferId" uuid NOT NULL, "ProductTitleSnapshot" varchar(180) NOT NULL,
                "Platform" integer NOT NULL, "Capacity" integer NOT NULL, "Quantity" integer NOT NULL,
                "UnitBasePrice" numeric(18,2) NOT NULL,
                "DiscountPercent" numeric(5,2) NOT NULL,
                "UnitFinalPrice" numeric(18,2) NOT NULL,
                CONSTRAINT "FK_Items_Order" FOREIGN KEY ("OrderId") REFERENCES "Orders" ("Id") ON DELETE RESTRICT,
                CONSTRAINT "FK_Items_Product" FOREIGN KEY ("ProductId") REFERENCES "Products" ("Id") ON DELETE RESTRICT,
                CONSTRAINT "FK_Items_Offer" FOREIGN KEY ("ProductOfferId") REFERENCES "ProductOffers" ("Id") ON DELETE RESTRICT,
                CONSTRAINT "CK_OrderItem_Quantity" CHECK ("Quantity" > 0),
                CONSTRAINT "CK_OrderItem_Price" CHECK ("UnitBasePrice" >= 0 AND "UnitFinalPrice" >= 0)
            );
            CREATE INDEX "IX_OrderItems_OrderId" ON "OrderItems" ("OrderId");
            CREATE INDEX "IX_OrderItems_ProductId" ON "OrderItems" ("ProductId");
            CREATE INDEX "IX_OrderItems_ProductOfferId" ON "OrderItems" ("ProductOfferId");

            CREATE TABLE "PaymentTransactions" (
                "Id" uuid PRIMARY KEY, "OrderId" uuid NOT NULL,
                "Amount" numeric(18,2) NOT NULL, "Status" integer NOT NULL,
                "CreatedAt" timestamptz NOT NULL, "CompletedAt" timestamptz NOT NULL,
                "Provider" varchar(50) NOT NULL,
                CONSTRAINT "FK_Payment_Order" FOREIGN KEY ("OrderId") REFERENCES "Orders" ("Id") ON DELETE RESTRICT
            );
            CREATE UNIQUE INDEX "IX_PaymentTransactions_OrderId" ON "PaymentTransactions" ("OrderId");
            CREATE INDEX "IX_PaymentTransactions_Status_CompletedAt" ON "PaymentTransactions" ("Status", "CompletedAt");

            CREATE TABLE "ProductReviews" (
                "Id" uuid PRIMARY KEY, "ProductId" uuid NOT NULL, "UserId" uuid NOT NULL,
                "Rating" integer NOT NULL, "Comment" varchar(1500) NOT NULL,
                "CreatedAt" timestamptz NOT NULL, "UpdatedAt" timestamptz NOT NULL,
                CONSTRAINT "FK_Review_Product" FOREIGN KEY ("ProductId") REFERENCES "Products" ("Id") ON DELETE RESTRICT,
                CONSTRAINT "FK_Review_User" FOREIGN KEY ("UserId") REFERENCES "Users" ("Id") ON DELETE RESTRICT,
                CONSTRAINT "CK_Review_Rating" CHECK ("Rating" >= 1 AND "Rating" <= 5)
            );
            CREATE UNIQUE INDEX "IX_ProductReviews_ProductId_UserId" ON "ProductReviews" ("ProductId", "UserId");
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DROP TABLE IF EXISTS "ProductReviews";
            DROP TABLE IF EXISTS "PaymentTransactions";
            DROP TABLE IF EXISTS "OrderItems";
            DROP TABLE IF EXISTS "Orders";
            DROP TABLE IF EXISTS "CartItems";
            DROP TABLE IF EXISTS "ProductOffers";
            DROP TABLE IF EXISTS "ProductImages";
            DROP TABLE IF EXISTS "ProductCategories";
            DROP TABLE IF EXISTS "Categories";
            DROP TABLE IF EXISTS "Products";
            DROP TABLE IF EXISTS "OtpSessions";
            DROP TABLE IF EXISTS "Users";
            """);
    }
}
