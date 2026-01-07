using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationModels;
using WebApplication1.Helpers.Filters;

namespace WebApplication1.Extensions
{
    public class AdminAreaTwoFactorConvention : IApplicationModelConvention
    {
        public void Apply(ApplicationModel application)
        {
            foreach (var controller in application.Controllers)
            {
                var areaAttribute = controller.Attributes.OfType<AreaAttribute>().FirstOrDefault();
                
                var areaRouteValue = controller.RouteValues.TryGetValue("area", out var area) ? area : null;

                if (string.Equals(areaAttribute?.RouteValue ?? areaRouteValue, "Admin", StringComparison.OrdinalIgnoreCase))
                {
                    controller.Filters.Add(new ServiceFilterAttribute(typeof(AdminTwoFactorEnforcementFilter)));
                }
            }
        }
    }
}


