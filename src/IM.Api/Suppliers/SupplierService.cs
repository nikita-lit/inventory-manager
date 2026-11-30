using IM.Api.Errors;
using IM.Core.Entities;
using IM.Data;
using Microsoft.EntityFrameworkCore;

namespace IM.Api.Suppliers;

public class SupplierService( InventoryDbContext db )
{
    public Task<List<SupplierResponse>> GetAllAsync( CancellationToken cancellationToken )
    {
        return db.Suppliers
            .OrderBy( x => x.Name )
            .Select( x => new SupplierResponse( x.Id, x.Name, x.Email, x.Phone ) )
            .ToListAsync( cancellationToken );
    }

    public async Task<SupplierResponse> CreateAsync( SupplierRequest request, CancellationToken cancellationToken )
    {
        var supplier = new Supplier();
        Apply( supplier, request );
        db.Suppliers.Add( supplier );
        await db.SaveChangesAsync( cancellationToken );
        return ToResponse( supplier );
    }

    public async Task<SupplierResponse> UpdateAsync( Guid id, SupplierRequest request,
        CancellationToken cancellationToken )
    {
        var supplier = await db.Suppliers.FindAsync( [id], cancellationToken );
        if ( supplier is null )
            throw ApiException.NotFound( "Supplier not found." );

        Apply( supplier, request );
        await db.SaveChangesAsync( cancellationToken );
        return ToResponse( supplier );
    }

    public async Task DeleteAsync( Guid id, CancellationToken cancellationToken )
    {
        var deleted = await db.Suppliers.Where( x => x.Id == id ).ExecuteDeleteAsync( cancellationToken );
        if ( deleted == 0 )
            throw ApiException.NotFound( "Supplier not found." );
    }

    private static void Apply( Supplier supplier, SupplierRequest request )
    {
        supplier.Name = request.Name;
        supplier.Email = request.Email;
        supplier.Phone = request.Phone;
    }

    private static SupplierResponse ToResponse( Supplier supplier )
    {
        return new SupplierResponse( supplier.Id, supplier.Name, supplier.Email, supplier.Phone );
    }
}
