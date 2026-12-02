<?xml version="1.0"?>
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
<xsl:output method="xml" indent="yes" omit-xml-declaration="yes"/>
<xsl:template match="/"><lib><xsl:for-each select="library/book"><b><t><xsl:value-of select="title"/></t><a><xsl:value-of select="author"/></a></b></xsl:for-each><mixed>text <b>bold</b> more</mixed></lib></xsl:template>
</xsl:stylesheet>
