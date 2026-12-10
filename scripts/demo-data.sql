-- Demo catalogue with a month of orders, for looking at the screens with realistic data.
-- Local databases only. Run it once; a second run does nothing:
--   docker compose exec -T im.db psql -U inventory -d inventory < scripts/demo-data.sql
-- scripts/demo-data-remove.sql takes it out again.
-- SQL instead of the API, because the API stamps every order and movement with the current time.
DO $$
DECLARE
    d int;
    order_no int;
    line_no int;
    order_id uuid;
    order_time timestamptz;
    product record;
    quantity int;
    line_id uuid;
    -- Popular products appear more than once, so they sell more.
    picks text[] := ARRAY['PK-501', 'PK-502', 'FA-301', 'SE-402', 'HT-104', 'FA-302', 'PK-501', 'SE-403', 'HT-101',
        'FA-303', 'PK-502', 'HT-105', 'SE-405', 'FA-304', 'PT-204', 'HT-102', 'SE-402', 'PT-201', 'PK-503', 'HT-103',
        'SE-404', 'PT-202', 'PK-504', 'PT-203', 'SE-401', 'FA-301'];
BEGIN
    IF EXISTS ( SELECT 1 FROM "Suppliers" WHERE "Name" = 'Nordic Tools OÜ' ) THEN
        RAISE NOTICE 'Demo data is already loaded.';
        RETURN;
    END IF;

    INSERT INTO "Categories" ( "Id", "Name" )
    SELECT gen_random_uuid(), name
    FROM unnest( ARRAY['Hand tools', 'Power tools', 'Fasteners', 'Safety equipment', 'Packaging'] ) AS name;

    INSERT INTO "Suppliers" ( "Id", "Name", "Email", "Phone" )
    VALUES ( gen_random_uuid(), 'Nordic Tools OÜ', 'sales@nordictools.example', '+372 600 1001' ),
           ( gen_random_uuid(), 'Baltic Fasteners AS', 'orders@balticfasteners.example', '+372 600 2002' ),
           ( gen_random_uuid(), 'SafeWork Supply', 'hello@safework.example', '+372 600 3003' ),
           ( gen_random_uuid(), 'PackRight OÜ', 'info@packright.example', '+372 600 4004' );

    CREATE TEMP TABLE demo_products ( sku text, name text, category text, supplier text, price numeric, minimum int, initial int )
        ON COMMIT DROP;
    INSERT INTO demo_products
    VALUES ( 'HT-101', 'Claw hammer 450 g', 'Hand tools', 'Nordic Tools OÜ', 18.90, 10, 60 ),
           ( 'HT-102', 'Screwdriver set, 12 pcs', 'Hand tools', 'Nordic Tools OÜ', 24.50, 8, 40 ),
           ( 'HT-103', 'Adjustable wrench 250 mm', 'Hand tools', 'Nordic Tools OÜ', 16.40, 6, 35 ),
           ( 'HT-104', 'Utility knife with 10 blades', 'Hand tools', 'Nordic Tools OÜ', 7.90, 15, 80 ),
           ( 'HT-105', 'Tape measure 5 m', 'Hand tools', 'Nordic Tools OÜ', 9.60, 12, 70 ),
           ( 'HT-106', 'Spirit level 60 cm', 'Hand tools', 'Nordic Tools OÜ', 21.00, 5, 4 ),
           ( 'PT-201', 'Cordless drill 18 V', 'Power tools', 'Nordic Tools OÜ', 129.00, 4, 18 ),
           ( 'PT-202', 'Angle grinder 125 mm', 'Power tools', 'Nordic Tools OÜ', 79.90, 3, 12 ),
           ( 'PT-203', 'Jigsaw 650 W', 'Power tools', 'Nordic Tools OÜ', 94.50, 3, 9 ),
           ( 'PT-204', 'Battery 18 V 4 Ah', 'Power tools', 'Nordic Tools OÜ', 59.00, 6, 25 ),
           ( 'FA-301', 'Wood screws 4×40 mm, 200 pcs', 'Fasteners', 'Baltic Fasteners AS', 8.40, 30, 220 ),
           ( 'FA-302', 'Wall plugs 8 mm, 100 pcs', 'Fasteners', 'Baltic Fasteners AS', 5.20, 25, 160 ),
           ( 'FA-303', 'Hex bolts M10×60, 50 pcs', 'Fasteners', 'Baltic Fasteners AS', 12.80, 20, 90 ),
           ( 'FA-304', 'Washers M10, 100 pcs', 'Fasteners', 'Baltic Fasteners AS', 4.10, 20, 110 ),
           ( 'FA-305', 'Cable ties 200 mm, 100 pcs', 'Fasteners', 'Baltic Fasteners AS', 3.90, 40, 0 ),
           ( 'SE-401', 'Safety helmet, white', 'Safety equipment', 'SafeWork Supply', 14.90, 10, 3 ),
           ( 'SE-402', 'Work gloves, size L', 'Safety equipment', 'SafeWork Supply', 6.50, 30, 140 ),
           ( 'SE-403', 'Safety glasses, clear', 'Safety equipment', 'SafeWork Supply', 7.80, 20, 75 ),
           ( 'SE-404', 'Hearing protectors', 'Safety equipment', 'SafeWork Supply', 19.90, 8, 30 ),
           ( 'SE-405', 'High-visibility vest', 'Safety equipment', 'SafeWork Supply', 8.90, 15, 55 ),
           ( 'PK-501', 'Cardboard box 40×30×30 cm', 'Packaging', 'PackRight OÜ', 1.40, 100, 600 ),
           ( 'PK-502', 'Packing tape 48 mm × 66 m', 'Packaging', 'PackRight OÜ', 2.90, 50, 240 ),
           ( 'PK-503', 'Stretch film 500 mm', 'Packaging', 'PackRight OÜ', 17.50, 10, 45 ),
           ( 'PK-504', 'Bubble wrap 1 × 50 m', 'Packaging', 'PackRight OÜ', 24.00, 5, 14 );

    INSERT INTO "Products" ( "Id", "Sku", "Name", "Price", "MinimumStock", "CategoryId", "SupplierId" )
    SELECT gen_random_uuid(), d.sku, d.name, d.price, d.minimum, c."Id", s."Id"
    FROM demo_products d
    JOIN "Categories" c ON c."Name" = d.category
    JOIN "Suppliers" s ON s."Name" = d.supplier;

    -- The opening delivery 40 days ago; the stock is tracked here so no order takes more than there is.
    CREATE TEMP TABLE demo_stock ON COMMIT DROP AS
    SELECT p."Id" AS id, p."Sku" AS sku, p."Price" AS price, p."CategoryId" AS category_id, d.initial AS stock
    FROM "Products" p JOIN demo_products d ON d.sku = p."Sku";

    INSERT INTO "StockMovements" ( "Id", "ProductId", "Direction", "Quantity", "OccurredAt", "Reason" )
    SELECT gen_random_uuid(), id, 1, stock, date_trunc( 'day', now() ) - interval '40 days' + interval '8 hours',
           'Opening stock'
    FROM demo_stock WHERE stock > 0;

    FOR d IN REVERSE 29..0 LOOP
        -- A restock of the fast movers in the middle of the month.
        IF d = 12 THEN
            INSERT INTO "StockMovements" ( "Id", "ProductId", "Direction", "Quantity", "OccurredAt", "Reason" )
            SELECT gen_random_uuid(), id, 1, 150, date_trunc( 'day', now() ) - interval '12 days' + interval '7 hours',
                   'Supplier delivery'
            FROM demo_stock WHERE sku IN ( 'PK-501', 'PK-502', 'FA-301', 'SE-402' );
            UPDATE demo_stock SET stock = stock + 150 WHERE sku IN ( 'PK-501', 'PK-502', 'FA-301', 'SE-402' );
        END IF;

        FOR order_no IN 1..( 1 + ( d * 7 + 3 ) % 4 ) LOOP
            order_id := gen_random_uuid();
            order_time := least( date_trunc( 'day', now() ) - make_interval( days => d )
                + make_interval( hours => 8 + order_no * 2, mins => ( d * 17 + order_no * 11 ) % 60 ),
                now() - interval '5 minutes' );
            INSERT INTO "Orders" ( "Id", "CreatedAt" ) VALUES ( order_id, order_time );

            FOR line_no IN 1..( 1 + ( d + order_no ) % 3 ) LOOP
                SELECT * INTO product FROM demo_stock
                WHERE sku = picks[1 + ( d * 13 + order_no * 7 + line_no * 5 ) % array_length( picks, 1 )];
                quantity := 1 + ( d + order_no * line_no ) % 4;
                IF product.sku LIKE 'PK-50%' OR product.sku LIKE 'FA-30%' THEN
                    quantity := quantity * 5;
                END IF;

                -- The API allows each product once per order and never more than in stock.
                CONTINUE WHEN product.stock < quantity
                    OR EXISTS ( SELECT 1 FROM "OrderLines" WHERE "OrderId" = order_id AND "ProductId" = product.id );

                line_id := gen_random_uuid();
                INSERT INTO "OrderLines" ( "Id", "OrderId", "ProductId", "CategoryId", "Quantity", "UnitPrice" )
                VALUES ( line_id, order_id, product.id, product.category_id, quantity, product.price );
                INSERT INTO "StockMovements" ( "Id", "ProductId", "Direction", "Quantity", "OccurredAt", "OrderLineId" )
                VALUES ( gen_random_uuid(), product.id, 2, quantity, order_time, line_id );
                UPDATE demo_stock SET stock = stock - quantity WHERE id = product.id;
            END LOOP;

            -- Every line may have been skipped for lack of stock.
            IF NOT EXISTS ( SELECT 1 FROM "OrderLines" WHERE "OrderId" = order_id ) THEN
                DELETE FROM "Orders" WHERE "Id" = order_id;
            END IF;
        END LOOP;
    END LOOP;

    -- A few manual movements, as a warehouse would record them.
    INSERT INTO "StockMovements" ( "Id", "ProductId", "Direction", "Quantity", "OccurredAt", "Reason" )
    SELECT gen_random_uuid(), id, 2, 2, date_trunc( 'day', now() ) - interval '7 days' + interval '15 hours',
           'Damaged in storage'
    FROM demo_stock WHERE sku = 'PK-503' AND stock >= 2;
    INSERT INTO "StockMovements" ( "Id", "ProductId", "Direction", "Quantity", "OccurredAt", "Reason" )
    SELECT gen_random_uuid(), id, 1, 3, date_trunc( 'day', now() ) - interval '3 days' + interval '16 hours',
           'Inventory count correction'
    FROM demo_stock WHERE sku = 'HT-104';
END $$;
