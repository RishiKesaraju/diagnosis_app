import streamlit as st
from PIL import Image
import tensorflow as tf
import numpy as np
import os
from openai import OpenAI

# Load the TensorFlow Lite model
def load_tflite_model(model_path):
    try:
        interpreter = tf.lite.Interpreter(model_path=model_path)
        interpreter.allocate_tensors()
        return interpreter
    except Exception as e:
        st.error(f"Error loading TensorFlow Lite model: {e}")
        return None

# Preprocess image
def preprocess_image(image_path, target_size=(224, 224)):
    img = Image.open(image_path)
    img = img.resize(target_size)
    img_array = np.array(img) / 255.0
    img_array = np.expand_dims(img_array, axis=0)
    return img_array.astype(np.float32)

# Generate wound prediction and treatment
def get_wound_prediction(image_path, interpreter, class_labels):
    img_array = preprocess_image(image_path)
    input_details = interpreter.get_input_details()
    output_details = interpreter.get_output_details()
    interpreter.set_tensor(input_details[0]['index'], img_array)
    interpreter.invoke()
    output_data = interpreter.get_tensor(output_details[0]['index'])
    predicted_index = np.argmax(output_data)
    predicted_label = class_labels[predicted_index]

    client = OpenAI(api_key="your-openai-api-key")
    response = client.chat.completions.create(
        model="gpt-3.5-turbo",
        messages=[
            {"role": "system", "content": "You are a medical assistant that provides wound treatment advice."},
            {"role": "user", "content": f"Provide treatment suggestions for a {predicted_label} wound."}
        ]
    )
    return predicted_label, response.choices[0].message.content

# App Layout
st.set_page_config(page_title="AI Wound Diagnosis", layout="centered")
st.title("AI Wound Diagnosis and Treatment")

# Sidebar for navigation
tab = st.sidebar.radio("Navigate", ["Diagnosis", "About"])

if tab == "Diagnosis":
    st.subheader("Upload a Wound Image for Diagnosis")
    uploaded_image = st.file_uploader("Choose an image...", type=["jpg", "jpeg", "png"])
    if uploaded_image:
        image = Image.open(uploaded_image)
        st.image(image, caption="Uploaded Image", use_column_width=True)

        # Save temporarily for processing
        image_path = "temp_image.jpg"
        with open(image_path, "wb") as f:
            f.write(uploaded_image.getbuffer())

        # Load model and predict
        model_path = "model_optimized.tflite"
        class_labels = ["Burn", "Laceration", "Ulcer"]  # Example labels
        if os.path.exists(model_path):
            interpreter = load_tflite_model(model_path)
            if interpreter:
                with st.spinner("Processing image..."):
                    prediction, treatment = get_wound_prediction(image_path, interpreter, class_labels)
                st.success(f"**Diagnosis:** {prediction}")
                st.subheader("Treatment Recommendations")
                st.write(treatment)
            else:
                st.error("Failed to load the model.")
        else:
            st.error(f"Model file not found: {model_path}")

elif tab == "About":
    st.subheader("About This App")
    st.write("This app uses AI to analyze wound images and provide treatment recommendations.")

