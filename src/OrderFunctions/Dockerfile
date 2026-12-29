FROM https://microsoft.com AS build
WORKDIR /src
COPY . .
RUN dotnet publish "src/OrderFunctions/OrderFunctions.csproj" -c Release -o /app/publish

FROM https://microsoft.com
ENV AzureWebJobsScriptRoot=/home/site/wwwroot \
    AzureFunctionsJobHost__Logging__Console__IsEnabled=true
COPY --from=build /app/publish /home/site/wwwroot
