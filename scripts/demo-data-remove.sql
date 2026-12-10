-- Removes what scripts/demo-data.sql added, and nothing else:
--   docker compose exec -T im.db psql -U inventory -d inventory < scripts/demo-data-remove.sql
BEGIN;

CREATE TEMP TABLE demo_products ON COMMIT DROP AS
SELECT p."Id" FROM "Products" p JOIN "Suppliers" s ON s."Id" = p."SupplierId"
WHERE s."Name" IN ( 'Nordic Tools OÜ', 'Baltic Fasteners AS', 'SafeWork Supply', 'PackRight OÜ' );

-- Orders that also hold other products are kept; only their demo lines go.
CREATE TEMP TABLE demo_orders ON COMMIT DROP AS
SELECT DISTINCT "OrderId" AS "Id" FROM "OrderLines" WHERE "ProductId" IN ( SELECT "Id" FROM demo_products )
EXCEPT
SELECT "OrderId" FROM "OrderLines" WHERE "ProductId" NOT IN ( SELECT "Id" FROM demo_products );

DELETE FROM "StockMovements" WHERE "ProductId" IN ( SELECT "Id" FROM demo_products );
DELETE FROM "OrderLines" WHERE "ProductId" IN ( SELECT "Id" FROM demo_products );
DELETE FROM "Orders" WHERE "Id" IN ( SELECT "Id" FROM demo_orders );
DELETE FROM "Products" WHERE "Id" IN ( SELECT "Id" FROM demo_products );
DELETE FROM "Categories"
WHERE "Name" IN ( 'Hand tools', 'Power tools', 'Fasteners', 'Safety equipment', 'Packaging' )
  AND NOT EXISTS ( SELECT 1 FROM "Products" WHERE "CategoryId" = "Categories"."Id" );
DELETE FROM "Suppliers" WHERE "Name" IN ( 'Nordic Tools OÜ', 'Baltic Fasteners AS', 'SafeWork Supply', 'PackRight OÜ' );

COMMIT;
