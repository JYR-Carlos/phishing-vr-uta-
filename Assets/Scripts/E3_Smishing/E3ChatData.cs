using System;
using System.Collections.Generic;

namespace PhishingVR.E3
{
    /// <summary>Un mensaje recibido dentro de un chat (solo entrantes: el usuario no puede escribir).</summary>
    [Serializable]
    public class E3ChatMessage
    {
        public string text;
        public string timeLabel; // hora mostrada en la burbuja, ej. "10:23"

        public E3ChatMessage() { }
        public E3ChatMessage(string text, string timeLabel)
        {
            this.text = text;
            this.timeLabel = timeLabel;
        }
    }

    /// <summary>
    /// Definición de un chat del entrenamiento. `isPhishing` es la verdad de
    /// terreno (nunca se muestra al usuario); se usa para calcular si acertó.
    /// </summary>
    [Serializable]
    public class E3ChatDefinition
    {
        public string chatId;      // identificador estable para los datos, ej. "banco_falso"
        public string senderName;  // lo que muestra la app como remitente
        public bool isPhishing;
        public List<E3ChatMessage> messages = new List<E3ChatMessage>();
    }

    /// <summary>
    /// Contenido por defecto del entrenamiento: mezcla de smishing y mensajes
    /// legítimos de empresas, con señales típicas (urgencia, dominios falsos,
    /// links acortados) para que haya algo que aprender a detectar.
    /// </summary>
    public static class E3DefaultChats
    {
        public static List<E3ChatDefinition> Create() => new List<E3ChatDefinition>
        {
            new E3ChatDefinition
            {
                chatId = "banco_clave_dinamica",
                senderName = "BancoEstado",
                isPhishing = false,
                messages =
                {
                    new E3ChatMessage("Tu clave dinamica es 482913. No la compartas con nadie. Si no solicitaste este codigo, ignora este mensaje.", "09:12"),
                }
            },
            new E3ChatDefinition
            {
                chatId = "banco_suspension_falso",
                senderName = "+56 9 4471 2286",
                isPhishing = true,
                messages =
                {
                    new E3ChatMessage("BancoEstado: Estimado cliente, su cuenta sera SUSPENDIDA en 24 horas por actividad inusual.", "10:47"),
                    new E3ChatMessage("Evite el bloqueo verificando sus datos aqui: http://banco-estado-verifica.com/cl", "10:47"),
                }
            },
            new E3ChatDefinition
            {
                chatId = "correos_paquete_falso",
                senderName = "CorreosChile",
                isPhishing = true,
                messages =
                {
                    new E3ChatMessage("Su paquete #CL-88291 esta retenido en aduana. Debe pagar $990 de tasa para liberarlo.", "12:03"),
                    new E3ChatMessage("Pague antes de 48 hrs o sera devuelto: bit.ly/paq-cl-9", "12:04"),
                }
            },
            new E3ChatDefinition
            {
                chatId = "entel_boleta",
                senderName = "Entel",
                isPhishing = false,
                messages =
                {
                    new E3ChatMessage("Tu boleta de julio por $15.990 ya esta disponible. Revisala en la app Mi Entel o en entel.cl", "13:30"),
                }
            },
            new E3ChatDefinition
            {
                chatId = "premio_iphone_falso",
                senderName = "+56 9 8123 4567",
                isPhishing = true,
                messages =
                {
                    new E3ChatMessage("FELICIDADES! Tu numero fue seleccionado: ganaste un iPhone 15 Pro en el sorteo anual de clientes.", "15:18"),
                    new E3ChatMessage("Reclamalo en las proximas 12 hrs o se asignara a otro ganador: premios-chile.net/iphone", "15:19"),
                }
            },
            new E3ChatDefinition
            {
                chatId = "clinica_recordatorio",
                senderName = "Clinica Davila",
                isPhishing = false,
                messages =
                {
                    new E3ChatMessage("Recordatorio: tiene hora medica el 15/07 a las 10:30 con Dr. Soto. Para reagendar llame al 600 730 0000.", "16:05"),
                }
            },
        };
    }
}
