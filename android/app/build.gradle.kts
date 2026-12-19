// NovaLLM Android: távirányító a gépeden futó NovaLLM-hez. A felület ugyanaz a weboldal, az appba építve.
plugins {
    id("com.android.application")
}

val novaVersion = (project.findProperty("novaVersion") as String?) ?: "3.2.1"
val parts = novaVersion.split(".").map { it.toIntOrNull() ?: 0 } + listOf(0, 0, 0)

android {
    namespace = "com.novalabs.novallm"
    compileSdk = 35

    defaultConfig {
        applicationId = "com.novalabs.novallm"
        minSdk = 24
        targetSdk = 35
        versionCode = parts[0] * 10000 + parts[1] * 100 + parts[2]
        versionName = novaVersion
    }

    // Ha a GitHubon be van állítva az aláíró kulcs (ANDROID_KEYSTORE), azzal írja alá, így a frissítések települnek a régire.
    val ks = file("../release.jks")
    signingConfigs {
        if (ks.exists()) create("release") {
            storeFile = ks
            storePassword = System.getenv("ANDROID_KEY_PASSWORD")
            keyAlias = "novallm"
            keyPassword = System.getenv("ANDROID_KEY_PASSWORD")
        }
    }

    buildTypes {
        release {
            isMinifyEnabled = false
            signingConfig = if (ks.exists()) signingConfigs.getByName("release") else signingConfigs.getByName("debug")
        }
    }

    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_17
        targetCompatibility = JavaVersion.VERSION_17
    }
}

dependencies {
    implementation("androidx.webkit:webkit:1.12.1")
}
