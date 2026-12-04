using System.Reflection;
using Car.Api.Controllers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;

namespace Car.Api.Tests;

public class EndpointSecurityTests
{
    [Fact]
    public void Api_routes_are_not_anonymous()
    {
        var anonymousApi = Actions()
            .Where(action => action.Anonymous && action.Path.StartsWith("api", StringComparison.OrdinalIgnoreCase))
            .Select(action => action.Path)
            .ToList();

        Assert.Empty(anonymousApi);
    }

    [Fact]
    public void Anonymous_routes_are_only_the_sign_in_endpoints()
    {
        var anonymous = Actions().Where(action => action.Anonymous).Select(action => action.Path).Order().ToArray();

        Assert.Equal(["auth/login", "auth/logout"], anonymous);
    }

    private static IEnumerable<(string Path, bool Anonymous)> Actions()
    {
        var controllers = typeof(CarsController).Assembly.GetTypes()
            .Where(type => type.IsSubclassOf(typeof(ControllerBase)) && !type.IsAbstract);

        foreach (var controller in controllers)
        {
            var prefix = controller.GetCustomAttribute<RouteAttribute>()?.Template ?? "";
            var controllerAnonymous = controller.GetCustomAttribute<AllowAnonymousAttribute>() is not null;
            foreach (var method in controller.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly))
            {
                var verbs = method.GetCustomAttributes().OfType<HttpMethodAttribute>().ToArray();
                if (verbs.Length == 0)
                    continue;
                var template = verbs.Select(verb => verb.Template).FirstOrDefault(item => !string.IsNullOrWhiteSpace(item));
                var path = string.Join('/', new[] { prefix, template }.Where(part => !string.IsNullOrWhiteSpace(part)));
                var anonymous = controllerAnonymous || method.GetCustomAttribute<AllowAnonymousAttribute>() is not null;
                yield return (path, anonymous);
            }
        }
    }
}
