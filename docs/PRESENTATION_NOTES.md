# Foundit demonstration

## Submit and review a report

Open the user guide, then register or sign in. Submit a lost report with a distinctive description. In a second account, create a found report using different words for the same item. Leave the photos and coordinates empty to demonstrate text-only matching. Open the matches page after processing and inspect the similarity score, the two reports and the explanation.

For a visual example, include photos on both reports. Matching keeps description similarity as its main signal. Photo search is also available independently for finding visually similar found items. Review the evidence before claiming an item.

## Contact and handover

Open a found report and select your own lost report to claim it. Send a message, switch to the finder account and confirm the return after handover. Confirmation updates both reports and removes their report images and search vectors.

## Account settings

Switch the interface language, change the profile picture, or configure notifications. Location is optional. Use the report form’s location action to request browser permission. The application can accept a report without that permission.

## Running locally

The nginx web service proxies requests to the .NET API. MySQL stores reports, settings, messages, notifications and matching jobs. The Python service runs the multilingual sentence encoder, CLIP and FAISS. See the project README and Arabic startup guide for commands, ports and model settings.
