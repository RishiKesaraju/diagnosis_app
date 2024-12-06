import os
import numpy as np
import pandas as pd
import tensorflow as tf
from PIL import Image
import streamlit as st

# Function to load the TFLite model
def load_tflite_model(model_path):
    try:
        interpreter = tf.lite.Interpreter(model_path=model_path)
        interpreter.allocate_tensors()
        st.success("Model loaded successfully!")
        return interpreter
    except Exception as e:
        st.error(f"Failed to load the model: {e}")
        return None

# Function to preprocess the image
def preprocess_image(image_path, target_size=(224, 224)):
    try:
        img = Image.open(image_path).convert('RGB')  # Ensure RGB format
        img = img.resize(target_size)  # Resize to target dimensions
        img_array = np.array(img) / 255.0  # Normalize pixel values to [0, 1]
        return np.expand_dims(img_array, axis=0).astype(np.float32)  # Add batch dimension
    except Exception as e:
        st.error(f"Error during image preprocessing: {e}")
        return None

# Function to perform prediction
def get_wound(image_path, interpreter, class_labels):
    if not interpreter:
        st.error("The model is not loaded. Cannot perform prediction.")
        return

    try:
        # Preprocess the image
        image_array = preprocess_image(image_path)
        if image_array is None:
            st.error("Image preprocessing failed. Cannot perform prediction.")
            return

        # Get input and output details of the model
        input_details = interpreter.get_input_details()
        output_details = interpreter.get_output_details()

        # Check input tensor shape
        expected_shape = input_details[0]['shape']
        if image_array.shape != tuple(expected_shape):
            st.error(f"Input shape mismatch: Expected {expected_shape}, got {image_array.shape}")
            return

        # Perform inference
        interpreter.set_tensor(input_details[0]['index'], image_array)
        interpreter.invoke()

        # Get predictions
        predictions = interpreter.get_tensor(output_details[0]['index'])
        predicted_label_index = np.argmax(predictions)
        confidence = np.max(predictions) * 100
        predicted_label = class_labels.get(predicted_label_index, "Unknown")

        # Display results
        st.write(f"Prediction: **{predicted_label}**")
        st.write(f"Confidence: **{confidence:.2f}%**")
    except Exception as e:
        st.error(f"Error during model inference: {e}")

# Streamlit app
def main():
    st.title("Wound Classification with AI")

    # Paths to model and labels
    tflite_model_path = "./model_optimized.tflite"  # Use relative path for portability
    labels_path = "./labels.csv"

    # Load the model
    if os.path.exists(tflite_model_path):
        interpreter = load_tflite_model(tflite_model_path)
    else:
        interpreter = None
        st.error(f"The model file '{tflite_model_path}' does not exist.")

    # Load class labels
    class_labels = {}
    if os.path.exists(labels_path):
        try:
            labels_df = pd.read_csv(labels_path)
            class_labels = {row.Index: row['label'] for row in labels_df.itertuples()}
        except Exception as e:
            st.error(f"Error loading labels: {e}")
    else:
        st.error(f"The labels file '{labels_path}' does not exist.")

    # File uploader
    uploaded_file = st.file_uploader("Upload an image", type=["png", "jpg", "jpeg"])
    if uploaded_file:
        with open("temp_image.png", "wb") as f:
            f.write(uploaded_file.getbuffer())
        st.image("temp_image.png", caption="Uploaded Image", use_column_width=True)

        # Perform prediction if everything is ready
        if interpreter and class_labels:
            get_wound("temp_image.png", interpreter, class_labels)

if __name__ == "__main__":
    main()
