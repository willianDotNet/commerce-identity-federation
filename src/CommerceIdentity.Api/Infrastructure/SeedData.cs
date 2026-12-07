using CommerceIdentity.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace CommerceIdentity.Api.Infrastructure;

public static class SeedData
{
    public static async Task EnsureSeededAsync(AppDbContext db, CancellationToken ct = default)
    {
        if (await db.Organizations.AnyAsync(ct))
        {
            return;
        }

        var orgAlpha = new Organization
        {
            Id = "org-alpha",
            Name = "TechVarejo Brasil",
            Slug = "techvarejo-br",
            Segment = "Eletrônicos & Hardware"
        };

        var orgBeta = new Organization
        {
            Id = "org-beta",
            Name = "ModaSul Atacado",
            Slug = "modasul-atacado",
            Segment = "Vestuário & Têxtil"
        };

        db.Organizations.AddRange(orgAlpha, orgBeta);

        var memberships = new[]
        {
            new UserMembership
            {
                Subject = "ana.silva",
                Email = "ana.silva@federacom.example",
                DisplayName = "Ana Silva",
                OrganizationId = "org-alpha",
                Role = PlatformRole.CatalogAdmin
            },
            new UserMembership
            {
                Subject = "ana.silva",
                Email = "ana.silva@federacom.example",
                DisplayName = "Ana Silva",
                OrganizationId = "org-beta",
                Role = PlatformRole.Buyer
            },
            new UserMembership
            {
                Subject = "bruno.costa",
                Email = "bruno.costa@federacom.example",
                DisplayName = "Bruno Costa",
                OrganizationId = "org-alpha",
                Role = PlatformRole.Buyer
            },
            new UserMembership
            {
                Subject = "bruno.costa",
                Email = "bruno.costa@federacom.example",
                DisplayName = "Bruno Costa",
                OrganizationId = "org-beta",
                Role = PlatformRole.Seller
            },
            new UserMembership
            {
                Subject = "carla.mendes",
                Email = "carla.mendes@federacom.example",
                DisplayName = "Carla Mendes",
                OrganizationId = "org-alpha",
                Role = PlatformRole.StoreOperator
            },
            new UserMembership
            {
                Subject = "diego.rocha",
                Email = "diego.rocha@federacom.example",
                DisplayName = "Diego Rocha",
                OrganizationId = "org-alpha",
                Role = PlatformRole.Seller
            },
            new UserMembership
            {
                Subject = "diego.rocha",
                Email = "diego.rocha@federacom.example",
                DisplayName = "Diego Rocha",
                OrganizationId = "org-beta",
                Role = PlatformRole.CatalogAdmin
            }
        };

        db.UserMemberships.AddRange(memberships);

        var alphaProduct1 = new Product
        {
            Id = Guid.Parse("11111111-1111-1111-1111-111111111101"),
            OrganizationId = "org-alpha",
            Sku = "TV-NOTE-001",
            Name = "Notebook Pro 14\" M-Series",
            Description = "Ultrabook corporativo com 32GB RAM e SSD NVMe 1TB",
            Price = 8499.90m,
            StockQuantity = 18,
            Category = "Computadores",
            UpdatedBy = "ana.silva"
        };

        var alphaProduct2 = new Product
        {
            Id = Guid.Parse("11111111-1111-1111-1111-111111111102"),
            OrganizationId = "org-alpha",
            Sku = "TV-MON-002",
            Name = "Monitor 4K IPS 27\" USB-C",
            Description = "Monitor profissional calibrado de fábrica com hub USB-C 90W",
            Price = 2790.00m,
            StockQuantity = 35,
            Category = "Periféricos",
            UpdatedBy = "ana.silva"
        };

        var betaProduct1 = new Product
        {
            Id = Guid.Parse("22222222-2222-2222-2222-222222222201"),
            OrganizationId = "org-beta",
            Sku = "MS-JKT-101",
            Name = "Jaqueta Corta-Vento Impermeável (Lote 10un)",
            Description = "Grade atacado M/G/GG em tecido ripstop respirável",
            Price = 1890.00m,
            StockQuantity = 42,
            Category = "Linha Inverno",
            UpdatedBy = "diego.rocha"
        };

        var betaProduct2 = new Product
        {
            Id = Guid.Parse("22222222-2222-2222-2222-222222222202"),
            OrganizationId = "org-beta",
            Sku = "MS-CAM-102",
            Name = "Camiseta Algodão Pima Premium (Lote 20un)",
            Description = "Pack B2B cores neutras com certificação sustentável",
            Price = 1240.00m,
            StockQuantity = 60,
            Category = "Básicos",
            UpdatedBy = "diego.rocha"
        };

        db.Products.AddRange(alphaProduct1, alphaProduct2, betaProduct1, betaProduct2);

        var alphaOrderId = Guid.Parse("aaaa1111-1111-1111-1111-111111111101");
        var alphaOrder = new Order
        {
            Id = alphaOrderId,
            OrganizationId = "org-alpha",
            BuyerSubject = "bruno.costa",
            BuyerEmail = "bruno.costa@federacom.example",
            Status = OrderStatus.Confirmed,
            TotalAmount = 8499.90m,
            Items = new List<OrderItem>
            {
                new()
                {
                    OrderId = alphaOrderId,
                    ProductId = alphaProduct1.Id,
                    ProductName = alphaProduct1.Name,
                    Quantity = 1,
                    UnitPrice = alphaProduct1.Price
                }
            }
        };

        var betaOrderId = Guid.Parse("bbbb2222-2222-2222-2222-222222222201");
        var betaOrder = new Order
        {
            Id = betaOrderId,
            OrganizationId = "org-beta",
            BuyerSubject = "ana.silva",
            BuyerEmail = "ana.silva@federacom.example",
            Status = OrderStatus.Pending,
            TotalAmount = 3780.00m,
            Items = new List<OrderItem>
            {
                new()
                {
                    OrderId = betaOrderId,
                    ProductId = betaProduct1.Id,
                    ProductName = betaProduct1.Name,
                    Quantity = 2,
                    UnitPrice = betaProduct1.Price
                }
            }
        };

        db.Orders.AddRange(alphaOrder, betaOrder);

        await db.SaveChangesAsync(ct);
    }
}
