FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
ARG FUNCTION_NAME
WORKDIR /src
COPY . .
RUN dotnet publish "$FUNCTION_NAME/$FUNCTION_NAME.csproj" -c Release -o /home/site/wwwroot

FROM mcr.microsoft.com/azure-functions/dotnet-isolated:4-dotnet-isolated9.0
ENV AzureWebJobsScriptRoot=/home/site/wwwroot \
    AzureFunctionsJobHost__Logging__Console__IsEnabled=true
COPY --from=build /home/site/wwwroot /home/site/wwwroot
