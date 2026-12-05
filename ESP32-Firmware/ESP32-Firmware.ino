#include <Arduino.h>
#include <DHT.h>
#include <ArduinoJson.h>
#include <Preferences.h>




// ================= PIN CONFIGURATION =================




#define DHT_PIN 4
#define DHT_TYPE DHT22




#define SOIL_PIN 34
#define LDR_PIN 35




// ================= DEVICE CONFIGURATION =================




Preferences preferences;
String deviceCode = "";  // set from the app with Connect Device (saved in flash)




// ================= CALIBRATION =================




// Soil calibration
const int AIR_VALUE = 3150;
const int WATER_VALUE = 1400;




// Light calibration
const int LDR_DARK_RAW = 3500;
const int LDR_BRIGHT_RAW = 500;




// ================= TIMING =================




const unsigned long SEND_INTERVAL = 3000;
unsigned long lastSendTime = 0;




// ================= SENSOR OBJECT =================




DHT dht(DHT_PIN, DHT_TYPE);




// ================= DEVICE CODE FUNCTIONS =================




void loadDeviceCode() {
  preferences.begin("sprouty", false);




  deviceCode = preferences.getString("deviceCode", "");




  if (deviceCode.length() > 0) {
    Serial.println("DeviceCode loaded from memory:");
    Serial.println(deviceCode);
  } else {
    Serial.println("No DeviceCode saved.");
    Serial.println("Use: SET_DEVICE_CODE=YOUR_CODE");
  }
}






void saveDeviceCode(String newCode) {
  newCode.trim();


  if (!newCode.startsWith("SPR-") || newCode.length() < 10) {
    Serial.println("DEVICE_CODE_SET_ERROR:INVALID_FORMAT");
    return;
  }


  size_t savedLength = preferences.putString("deviceCode", newCode);


  if (savedLength == 0) {
    Serial.println("DEVICE_CODE_SET_ERROR:SAVE_FAILED");
    return;
  }


  deviceCode = newCode;


  Serial.print("DEVICE_CODE_SET_OK:");
  Serial.println(deviceCode);
}






// ================= SERIAL COMMANDS =================




void handleSerialCommands() {
  if (!Serial.available()) {
    return;
  }




  String command = Serial.readStringUntil('\n');
  command.trim();




  if (command.startsWith("SET_DEVICE_CODE=")) {
    String newCode = command.substring(16);
    saveDeviceCode(newCode);
  }
  else if (command == "GET_DEVICE_CODE") {
    if (deviceCode.length() > 0) {
      Serial.print("Current DeviceCode: ");
      Serial.println(deviceCode);
    } else {
      Serial.println("No DeviceCode configured.");
    }
  }
  else if (command == "CLEAR_DEVICE_CODE") {
    preferences.remove("deviceCode");
    deviceCode = "";
    Serial.println("DeviceCode cleared.");
  }
  else if (command.length() > 0) {
    Serial.println("Unknown command.");
  }
}




// ================= SENSOR READING =================




void sendSensorReading() {




  if (deviceCode.length() == 0) {
    Serial.println("ERROR: DeviceCode is not configured.");
    return;
  }




  // Read DHT22
  float temperature = dht.readTemperature();
  float humidity = dht.readHumidity();




  // Read analog sensors
  int soilRaw = analogRead(SOIL_PIN);
  int ldrRaw = analogRead(LDR_PIN);




  // Validate DHT22
  if (isnan(temperature) || isnan(humidity)) {
    Serial.println("ERROR: Failed to read DHT22");
    return;
  }




  // Calculate soil moisture
  int soilPercent = map(
    soilRaw,
    AIR_VALUE,
    WATER_VALUE,
    0,
    100
  );




  soilPercent = constrain(soilPercent, 0, 100);




  // Calculate light level
  int lightLevel = map(
    ldrRaw,
    LDR_DARK_RAW,
    LDR_BRIGHT_RAW,
    0,
    100
  );




  lightLevel = constrain(lightLevel, 0, 100);




  // Build JSON
  JsonDocument doc;




  doc["deviceCode"] = deviceCode;
  doc["temperature"] = temperature;
  doc["humidity"] = humidity;




  doc["ldrRaw"] = ldrRaw;
  doc["lightLevel"] = lightLevel;




  doc["soilRaw"] = soilRaw;
  doc["soilPercent"] = soilPercent;




  // Send reading through Serial
  serializeJson(doc, Serial);
  Serial.println();
}




// ================= SETUP =================




void setup() {




  Serial.begin(115200);
  Serial.setTimeout(100);




  analogReadResolution(12);




  pinMode(SOIL_PIN, INPUT);
  pinMode(LDR_PIN, INPUT);




  dht.begin();




  delay(2000);




  Serial.println();
  Serial.println("Sprouty ESP32 Sensor Station Started");




  loadDeviceCode();




  Serial.println("Available commands:");
  Serial.println("SET_DEVICE_CODE=SPR-XXXXXXXX");
  Serial.println("GET_DEVICE_CODE");
  Serial.println("CLEAR_DEVICE_CODE");
}




// ================= MAIN LOOP =================




void loop() {




  handleSerialCommands();




  unsigned long currentTime = millis();




  if (currentTime - lastSendTime >= SEND_INTERVAL) {




    lastSendTime = currentTime;




    sendSensorReading();
  }
}