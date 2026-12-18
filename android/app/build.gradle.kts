import java.util.Base64

plugins {
    id("com.android.application")
    id("org.jetbrains.kotlin.android")
    id("org.jetbrains.kotlin.plugin.compose")
}

val defaultAppVersion = rootProject.file("../VERSION").readText().trim()
require(defaultAppVersion.matches(Regex("""(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)"""))) {
    "VERSION must contain a semantic version such as 0.2.0"
}
val requestedAppVersion = providers.gradleProperty("appVersion").orElse(defaultAppVersion).get()
require(requestedAppVersion == defaultAppVersion) {
    "Android appVersion ($requestedAppVersion) must match the root VERSION file ($defaultAppVersion)."
}
val appVersion = defaultAppVersion
val versionParts = appVersion.split(".").map { it.toInt() }
require(versionParts.size == 3) { "VERSION must contain exactly three numeric components." }
val majorVersion = versionParts[0]
val minorVersion = versionParts[1]
val patchVersion = versionParts[2]
require(majorVersion in 0..21 && minorVersion in 0..999 && patchVersion in 0..99_999) {
    "VERSION exceeds the supported Android version-code component ranges."
}
val appVersionCodeLong = majorVersion.toLong() * 100_000_000L +
    minorVersion.toLong() * 100_000L + patchVersion.toLong()
require(appVersionCodeLong in 1L..2_100_000_000L) {
    "VERSION produces an Android versionCode outside the supported range."
}
val appVersionCode = appVersionCodeLong.toInt()

android {
    namespace = "com.swiftshare.android"
    compileSdk = 35

    defaultConfig {
        applicationId = "com.swiftshare.android"
        minSdk = 29
        targetSdk = 35
        versionCode = appVersionCode
        versionName = appVersion
        testInstrumentationRunner = "androidx.test.runner.AndroidJUnitRunner"
    }

    signingConfigs {
        create("release") {
            val encodedKeyStore = System.getenv("ANDROID_KEYSTORE_BASE64")
            val keyStorePassword = System.getenv("ANDROID_KEYSTORE_PASSWORD")
            val keyAliasName = System.getenv("ANDROID_KEY_ALIAS")
            val keyPasswordValue = System.getenv("ANDROID_KEY_PASSWORD")
            if (!encodedKeyStore.isNullOrBlank()) {
                val keyStoreFile = layout.buildDirectory.file("secure-signing/release.jks").get().asFile
                keyStoreFile.parentFile.mkdirs()
                keyStoreFile.writeBytes(Base64.getDecoder().decode(encodedKeyStore))
                storeFile = keyStoreFile
            }
            storePassword = keyStorePassword.orEmpty()
            keyAlias = keyAliasName.orEmpty()
            keyPassword = keyPasswordValue.orEmpty()
        }
    }

    buildTypes {
        release {
            isMinifyEnabled = false
            signingConfig = signingConfigs.getByName("release")
        }
    }

    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_17
        targetCompatibility = JavaVersion.VERSION_17
    }
    kotlinOptions { jvmTarget = "17" }
    buildFeatures {
        compose = true
        buildConfig = true
    }
    packaging {
        resources { excludes += "/META-INF/{AL2.0,LGPL2.1}" }
    }
}


val generateLauncherIcon = tasks.register("generateLauncherIcon") {
    val encodedIcon = rootProject.file("../assets/swift-share-wifi-icon.png.b64")
    val outputIcon = layout.projectDirectory.file("src/main/res/drawable-nodpi/ic_launcher.png")
    inputs.file(encodedIcon)
    outputs.file(outputIcon)
    doLast {
        val imageBytes = Base64.getDecoder().decode(encodedIcon.readText().trim())
        val outputFile = outputIcon.asFile
        outputFile.parentFile.mkdirs()
        outputFile.writeBytes(imageBytes)
    }
}

tasks.named("preBuild").configure {
    dependsOn(generateLauncherIcon)
}

dependencies {
    implementation(platform("androidx.compose:compose-bom:2024.12.01"))
    implementation("androidx.activity:activity-compose:1.10.0")
    implementation("androidx.core:core-ktx:1.15.0")
    implementation("androidx.lifecycle:lifecycle-runtime-ktx:2.8.7")
    implementation("androidx.lifecycle:lifecycle-runtime-compose:2.8.7")
    implementation("androidx.camera:camera-camera2:1.4.2")
    implementation("androidx.camera:camera-lifecycle:1.4.2")
    implementation("androidx.camera:camera-view:1.4.2")
    implementation("com.google.zxing:core:3.5.3")
    implementation("androidx.compose.ui:ui")
    implementation("androidx.compose.ui:ui-tooling-preview")
    implementation("androidx.compose.material3:material3")
    implementation("androidx.compose.material:material-icons-extended")
    debugImplementation("androidx.compose.ui:ui-tooling")

    testImplementation("junit:junit:4.13.2")
}
