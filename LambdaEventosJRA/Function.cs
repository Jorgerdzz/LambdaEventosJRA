using Amazon.Lambda.Core;
using Amazon.Lambda.APIGatewayEvents;
using Amazon.SecretsManager;
using Amazon.SecretsManager.Model;
using OpenAI;
using OpenAI.Chat;
using System.ClientModel;
using System.Text.Json;

// El Assembly attribute le dice a AWS Lambda cómo serializar los datos de entrada y salida
[assembly: LambdaSerializer(typeof(Amazon.Lambda.Serialization.SystemTextJson.DefaultLambdaJsonSerializer))]

namespace LambdaEventosJRA
{
    public class Function
    {
        // 1. Método para recuperar los secretos de AWS
        private async Task<Dictionary<string, string>> GetSecretAsync()
        {
            string secretName = "ExamenConciertos/OpenAIKeys"; // ¡Asegúrate de que este nombre coincide con el de AWS!
            string region = "us-east-1"; // Cambia la región si tu AWS está configurado en otra

            IAmazonSecretsManager client = new AmazonSecretsManagerClient(Amazon.RegionEndpoint.GetBySystemName(region));
            GetSecretValueRequest request = new GetSecretValueRequest
            {
                SecretId = secretName,
                VersionStage = "AWSCURRENT"
            };

            GetSecretValueResponse response = await client.GetSecretValueAsync(request);

            // Los secretos se devuelven como un string JSON, lo convertimos a Diccionario
            string secretString = response.SecretString;
            return JsonSerializer.Deserialize<Dictionary<string, string>>(secretString);
        }

        // 2. Esta es la función principal que ejecuta AWS Lambda
        // Recibe un string (la pregunta del usuario) y devuelve un string (la respuesta de la IA)
        public async Task<APIGatewayProxyResponse> FunctionHandler(APIGatewayProxyRequest requestEvent, ILambdaContext context)
        {
            try
            {
                // Extraer la pregunta del body o de los query parameters
                string question = requestEvent.Body ?? "";

                // A. Obtenemos las credenciales desde AWS Secrets Manager
                var secrets = await GetSecretAsync();
                string endpoint = secrets["OpenAI_Endpoint"];
                string apiKey = secrets["OpenAI_ApiKey"];
                string deploymentName = "gpt-4.1";

                // B. Configuramos el cliente de OpenAI (Adaptado del código de tu profesor)
                ChatClient client = new(
                    credential: new ApiKeyCredential(apiKey),
                    model: deploymentName,
                    options: new OpenAIClientOptions()
                    {
                        Endpoint = new Uri(endpoint),
                    });

                // C. Mandamos la pregunta a la IA
                ChatCompletion completion = await client.CompleteChatAsync(
                     [
                         new SystemChatMessage("Eres un experto en música y conciertos. Responde de forma concisa."),
                         new UserChatMessage(question),
                     ]);

                // D. Extraemos la respuesta (Cogemos el primer fragmento de texto)
                string respuesta = "";
                foreach (ChatMessageContentPart contentPart in completion.Content)
                {
                    respuesta += contentPart.Text;
                }

                return new APIGatewayProxyResponse
                {
                    StatusCode = 200,
                    Body = respuesta,
                    Headers = new Dictionary<string, string> { { "Content-Type", "text/plain" } }
                };
            }
            catch (System.Exception ex)
            {
                // Si algo falla, devolvemos el error para saber qué pasó
                context.Logger.LogLine($"Error: {ex.Message}");
                return new APIGatewayProxyResponse
                {
                    StatusCode = 500,
                    Body = "Error procesando la solicitud: " + ex.Message,
                    Headers = new Dictionary<string, string> { { "Content-Type", "text/plain" } }
                };
            }
        }
    }
}